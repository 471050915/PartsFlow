using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.MasterData;

namespace PartsFlow.Infrastructure.Persistence.Repositories;

public class PartArchiveRepository(PartsFlowDbContext db, IStoreContext store) : IPartArchiveRepository
{
    // ===== 分类 =====

    public async Task<List<PartCategory>> ListCategoriesAsync(bool includeInactive, CancellationToken ct = default)
    {
        var q = db.PartCategories.AsNoTracking();
        if (!includeInactive) q = q.Where(c => c.IsActive);
        return await q.OrderBy(c => c.Level).ThenBy(c => c.Sort).ThenBy(c => c.Code).ToListAsync(ct);
    }

    public Task<PartCategory?> GetCategoryAsync(long id, CancellationToken ct = default) =>
        db.PartCategories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> CategoryCodeExistsAsync(string code, long? exceptId, CancellationToken ct = default) =>
        db.PartCategories.AnyAsync(c => c.Code == code && (exceptId == null || c.Id != exceptId), ct);

    public Task AddCategoryAsync(PartCategory category, CancellationToken ct = default)
    {
        db.PartCategories.Add(category);
        return Task.CompletedTask;
    }

    // ===== 主档 =====

    public Task<PartFamily?> FindFamilyAsync(string name, long? categoryId, CancellationToken ct = default) =>
        db.PartFamilies.FirstOrDefaultAsync(f => f.Name == name && f.CategoryId == categoryId, ct);

    public Task AddFamilyAsync(PartFamily family, CancellationToken ct = default)
    {
        db.PartFamilies.Add(family);
        return Task.CompletedTask;
    }

    public async Task<string> NextFamilyNoAsync(CancellationToken ct = default)
    {
        var prefix = "F" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.PartFamilies.IgnoreQueryFilters()
            .Where(f => f.FamilyNo.StartsWith(prefix))
            .Select(f => f.FamilyNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : SafeSeq(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }

    // ===== 配件 =====

    public Task<Part?> GetPartAsync(long id, CancellationToken ct = default) =>
        db.Parts.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task AddPartAsync(Part part, CancellationToken ct = default)
    {
        db.Parts.Add(part);
        return Task.CompletedTask;
    }

    public Task AddPartsAsync(IEnumerable<Part> parts, CancellationToken ct = default)
    {
        db.Parts.AddRange(parts);
        return Task.CompletedTask;
    }

    public Task<bool> PartNoExistsAsync(string partNo, long? exceptId, CancellationToken ct = default) =>
        db.Parts.AnyAsync(p => p.PartNo == partNo && (exceptId == null || p.Id != exceptId), ct);

    public Task<bool> BarcodeExistsAsync(string barcode, long? exceptId, CancellationToken ct = default) =>
        db.Parts.AnyAsync(p => p.Barcode == barcode && (exceptId == null || p.Id != exceptId), ct);

    public async Task<string> NextPartNoAsync(CancellationToken ct = default)
    {
        var prefix = "P" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.Parts.IgnoreQueryFilters()
            .Where(p => p.PartNo.StartsWith(prefix))
            .Select(p => p.PartNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : SafeSeq(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }

    public async Task<HashSet<string>> ListPartNosAsync(CancellationToken ct = default)
    {
        var list = await db.Parts.IgnoreQueryFilters().Select(p => p.PartNo).ToListAsync(ct);
        return new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<HashSet<string>> ListBarcodesAsync(CancellationToken ct = default)
    {
        var list = await db.Parts.IgnoreQueryFilters()
            .Where(p => p.Barcode != null).Select(p => p.Barcode!).ToListAsync(ct);
        return new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
    }

    // ===== 子表 =====

    public Task<List<PartCode>> ListCodesAsync(long partId, CancellationToken ct = default) =>
        db.PartCodes.AsNoTracking().Where(c => c.PartId == partId).OrderBy(c => c.Id).ToListAsync(ct);

    public Task<List<PartFitment>> ListFitmentsAsync(long partId, CancellationToken ct = default) =>
        db.PartFitments.AsNoTracking().Where(f => f.PartId == partId).OrderBy(f => f.Id).ToListAsync(ct);

    public Task<List<PartSupplier>> ListPartSuppliersAsync(long partId, CancellationToken ct = default) =>
        db.PartSuppliers.AsNoTracking().Where(s => s.PartId == partId).OrderBy(s => s.Id).ToListAsync(ct);

    public Task<List<PartImage>> ListImagesAsync(long partId, CancellationToken ct = default) =>
        db.PartImages.AsNoTracking().Where(i => i.PartId == partId)
            .OrderByDescending(i => i.IsMain).ThenBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync(ct);

    public async Task ReplaceCodesAsync(long partId, IEnumerable<PartCode> codes, CancellationToken ct = default)
    {
        var existing = await db.PartCodes.Where(c => c.PartId == partId).ToListAsync(ct);
        var byCode = existing.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in codes)
        {
            var value = code.Code.Trim();
            if (value.Length == 0) continue;
            if (byCode.TryGetValue(value, out var row))
            {
                row.CodeType = code.CodeType;
                row.Note = code.Note;
                keep.Add(row.Code);
            }
            else
            {
                code.PartId = partId;
                code.Code = value;
                db.PartCodes.Add(code);
                keep.Add(value);
            }
        }
        foreach (var row in existing.Where(r => !keep.Contains(r.Code)))
            db.PartCodes.Remove(row);
    }

    public async Task ReplaceFitmentsAsync(long partId, IEnumerable<PartFitment> fitments,
        CancellationToken ct = default)
    {
        var existing = await db.PartFitments.Where(f => f.PartId == partId).ToListAsync(ct);
        db.PartFitments.RemoveRange(existing);
        foreach (var fitment in fitments)
        {
            fitment.PartId = partId;
            db.PartFitments.Add(fitment);
        }
    }

    public async Task ReplaceSuppliersAsync(long partId, IEnumerable<PartSupplier> suppliers,
        CancellationToken ct = default)
    {
        var existing = await db.PartSuppliers.Where(s => s.PartId == partId).ToListAsync(ct);
        var bySupplier = existing.ToDictionary(s => s.SupplierId);
        var keep = new HashSet<long>();
        foreach (var supplier in suppliers)
        {
            if (bySupplier.TryGetValue(supplier.SupplierId, out var row))
            {
                row.SupplierPartNo = supplier.SupplierPartNo;
                row.SupplyPrice = supplier.SupplyPrice;
                row.TaxIncluded = supplier.TaxIncluded;
                row.LeadDays = supplier.LeadDays;
                row.Moq = supplier.Moq;
                row.IsPrimary = supplier.IsPrimary;
                row.Remark = supplier.Remark;
                keep.Add(row.SupplierId);
            }
            else
            {
                supplier.PartId = partId;
                db.PartSuppliers.Add(supplier);
                keep.Add(supplier.SupplierId);
            }
        }
        foreach (var row in existing.Where(r => !keep.Contains(r.SupplierId)))
            db.PartSuppliers.Remove(row);
    }

    // ===== 图片 =====

    public Task<PartImage?> GetImageAsync(long partId, long imageId, CancellationToken ct = default) =>
        db.PartImages.FirstOrDefaultAsync(i => i.Id == imageId && i.PartId == partId, ct);

    public Task AddImageAsync(PartImage image, CancellationToken ct = default)
    {
        db.PartImages.Add(image);
        return Task.CompletedTask;
    }

    public Task RemoveImageAsync(PartImage image, CancellationToken ct = default)
    {
        db.PartImages.Remove(image);
        return Task.CompletedTask;
    }

    public async Task ClearMainImagesAsync(long partId, long? exceptId, CancellationToken ct = default)
    {
        var mains = await db.PartImages
            .Where(i => i.PartId == partId && i.IsMain && (exceptId == null || i.Id != exceptId))
            .ToListAsync(ct);
        foreach (var image in mains) image.IsMain = false;
    }

    // ===== 供应商 =====

    public async Task<List<SupplierOptionRow>> ListSupplierOptionsAsync(CancellationToken ct = default)
    {
        var rows = await db.Suppliers.AsNoTracking().OrderBy(s => s.SupplierNo)
            .Select(s => new { s.Id, s.Name }).ToListAsync(ct);
        return rows.Select(r => new SupplierOptionRow { Id = r.Id, Name = r.Name }).ToList();
    }

    public Task<Supplier?> FindSupplierByNameAsync(string name, CancellationToken ct = default) =>
        db.Suppliers.FirstOrDefaultAsync(s => s.Name == name, ct);

    // ===== 查询 =====

    public async Task<List<string>> ListBrandsAsync(CancellationToken ct = default) =>
        await db.Parts.AsNoTracking()
            .Where(p => p.Brand != null && p.Brand != "")
            .Select(p => p.Brand!)
            .Distinct()
            .OrderBy(b => b)
            .ToListAsync(ct);

    public async Task<PagedResult<PartArchiveRow>> QueryAsync(PartArchiveQuery query,
        IReadOnlyList<long>? categoryIds, CancellationToken ct = default)
    {
        var size = Math.Clamp(query.Size, 1, 200);
        var page = Math.Max(1, query.Page);
        var baseQuery = BuildQuery(query, categoryIds).OrderBy(p => p.PartNo);
        var joined = JoinNames(baseQuery);
        var total = await joined.CountAsync(ct);
        var raw = await joined.Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var rows = raw.Select(x => MapRow(x.Part, x.FamilyName, x.CategoryName)).ToList();
        await EnrichRowsAsync(rows, ct);
        return new PagedResult<PartArchiveRow>(total, rows);
    }

    public async Task<List<PartArchiveRow>> QueryForExportAsync(PartArchiveQuery query,
        IReadOnlyList<long>? categoryIds, CancellationToken ct = default)
    {
        var joined = JoinNames(BuildQuery(query, categoryIds).OrderBy(p => p.PartNo));
        var raw = await joined.Take(10000).ToListAsync(ct);
        var rows = raw.Select(x => MapRow(x.Part, x.FamilyName, x.CategoryName)).ToList();
        await EnrichRowsAsync(rows, ct);
        await EnrichExportAsync(rows, ct);
        return rows;
    }

    private async Task EnrichExportAsync(List<PartArchiveRow> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return;
        var ids = rows.Select(r => r.Id).ToList();

        var codes = await db.PartCodes.AsNoTracking()
            .Where(c => ids.Contains(c.PartId)).OrderBy(c => c.Id)
            .Select(c => new { c.PartId, c.Code }).ToListAsync(ct);
        var codeTexts = codes.GroupBy(c => c.PartId)
            .ToDictionary(g => g.Key, g => string.Join(";", g.Select(c => c.Code)));

        var fitments = await db.PartFitments.AsNoTracking()
            .Where(f => ids.Contains(f.PartId)).OrderBy(f => f.Id)
            .Select(f => new
            {
                f.PartId, f.Brand, f.Series, f.YearFrom, f.YearTo,
                f.EngineSpec, f.Config, f.Note,
            }).ToListAsync(ct);
        var fitmentTexts = fitments.GroupBy(f => f.PartId).ToDictionary(g => g.Key, g =>
            string.Join(";", g.Select(f => string.Join("|", new[]
            {
                f.Brand, f.Series, f.YearFrom?.ToString(), f.YearTo?.ToString(),
                f.EngineSpec, f.Config, f.Note,
            }.Select(v => v ?? "")))));

        var suppliers = await (from ps in db.PartSuppliers.AsNoTracking()
                               join s in db.Suppliers.AsNoTracking() on ps.SupplierId equals s.Id
                               where ids.Contains(ps.PartId)
                               orderby ps.IsPrimary descending, ps.Id
                               select new { ps.PartId, s.Name, ps.SupplyPrice }).ToListAsync(ct);
        var primarySuppliers = suppliers.GroupBy(x => x.PartId).ToDictionary(g => g.Key, g => g.First());

        foreach (var row in rows)
        {
            if (codeTexts.TryGetValue(row.Id, out var codeText)) row.ExportCodes = codeText;
            if (fitmentTexts.TryGetValue(row.Id, out var fitmentText)) row.ExportFitments = fitmentText;
            if (primarySuppliers.TryGetValue(row.Id, out var supplier))
            {
                row.PrimarySupplierName = supplier.Name;
                row.PrimarySupplyPrice = supplier.SupplyPrice;
            }
        }
    }

    public async Task<PartArchiveDetail?> GetDetailAsync(long id, CancellationToken ct = default)
    {
        var joined = JoinNames(db.Parts.AsNoTracking().Where(p => p.Id == id));
        var raw = await joined.FirstOrDefaultAsync(ct);
        if (raw is null) return null;

        var rows = new List<PartArchiveRow> { MapRow(raw.Part, raw.FamilyName, raw.CategoryName) };
        await EnrichRowsAsync(rows, ct);

        var codes = await db.PartCodes.AsNoTracking().Where(c => c.PartId == id)
            .OrderBy(c => c.Id).ToListAsync(ct);
        var fitments = await db.PartFitments.AsNoTracking().Where(f => f.PartId == id)
            .OrderBy(f => f.Brand).ThenBy(f => f.Series).ThenBy(f => f.Id).ToListAsync(ct);
        var suppliers = await (from ps in db.PartSuppliers.AsNoTracking()
                               join s in db.Suppliers.AsNoTracking() on ps.SupplierId equals s.Id
                               where ps.PartId == id
                               orderby ps.IsPrimary descending, ps.Id
                               select new PartSupplierRow
                               {
                                   Id = ps.Id, SupplierId = ps.SupplierId, SupplierName = s.Name,
                                   SupplierPartNo = ps.SupplierPartNo, SupplyPrice = ps.SupplyPrice,
                                   TaxIncluded = ps.TaxIncluded, LeadDays = ps.LeadDays, Moq = ps.Moq,
                                   IsPrimary = ps.IsPrimary, Remark = ps.Remark,
                               }).ToListAsync(ct);
        var images = await db.PartImages.AsNoTracking().Where(i => i.PartId == id)
            .OrderByDescending(i => i.IsMain).ThenBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => new PartImageRow
            {
                Id = i.Id, Url = i.Url, FileName = i.FileName, IsMain = i.IsMain, SortOrder = i.SortOrder,
            }).ToListAsync(ct);
        var stocks = await (from st in db.Stocks.AsNoTracking()
                            join w in db.Warehouses.AsNoTracking() on st.WarehouseId equals w.Id
                            where st.PartId == id
                            orderby w.Id
                            select new PartStockRow
                            {
                                WarehouseId = w.Id, WarehouseName = w.Name, Qty = st.Qty,
                                LockedQty = st.LockedQty, Available = st.Qty - st.LockedQty,
                                CostAmount = st.CostAmount,
                                AvgCost = st.Qty > 0 ? Math.Round(st.CostAmount / st.Qty, 4) : 0m,
                            }).ToListAsync(ct);

        return new PartArchiveDetail
        {
            Part = rows[0],
            Codes = codes.Select(c => new PartCodeRow
            {
                Id = c.Id, Code = c.Code, CodeType = c.CodeType, Note = c.Note,
            }).ToList(),
            Fitments = fitments.Select(f => new PartFitmentRow
            {
                Id = f.Id, Brand = f.Brand, Series = f.Series, YearFrom = f.YearFrom,
                YearTo = f.YearTo, EngineSpec = f.EngineSpec, Config = f.Config, Note = f.Note,
            }).ToList(),
            Suppliers = suppliers,
            Images = images,
            Stocks = stocks,
        };
    }

    private IQueryable<Part> BuildQuery(PartArchiveQuery query, IReadOnlyList<long>? categoryIds)
    {
        var q = db.Parts.AsNoTracking();
        if (!query.IncludeInactive) q = q.Where(p => p.IsActive);

        var k = query.Keyword?.Trim();
        if (!string.IsNullOrEmpty(k))
        {
            q = q.Where(p => p.PartNo.Contains(k) || p.Name.Contains(k)
                || (p.Alias != null && p.Alias.Contains(k))
                || (p.PinyinCode != null && p.PinyinCode.Contains(k))
                || (p.Barcode != null && p.Barcode.Contains(k))
                || db.PartCodes.Any(c => c.PartId == p.Id && c.Code.Contains(k))
                || db.PartFamilies.Any(f => f.Id == p.FamilyId
                    && (f.Name.Contains(k) || (f.Alias != null && f.Alias.Contains(k)))));
        }

        if (categoryIds is { Count: > 0 })
            q = q.Where(p => p.CategoryId != null && categoryIds.Contains(p.CategoryId.Value));

        var brand = query.Brand?.Trim();
        if (!string.IsNullOrEmpty(brand))
            q = q.Where(p => p.Brand != null && p.Brand.Contains(brand));

        var grade = query.QualityGrade?.Trim();
        if (!string.IsNullOrEmpty(grade)) q = q.Where(p => p.QualityGrade == grade);

        var fb = Normalize(query.FitmentBrand);
        var fs = Normalize(query.FitmentSeries);
        var fe = Normalize(query.EngineSpec);
        var fy = query.FitmentYear;
        if (!string.IsNullOrEmpty(fb) || !string.IsNullOrEmpty(fs)
            || !string.IsNullOrEmpty(fe) || fy.HasValue)
        {
            q = q.Where(p => db.PartFitments.Any(f => f.PartId == p.Id
                && (fb == null || (f.Brand != null && f.Brand.Contains(fb)))
                && (fs == null || (f.Series != null && f.Series.Contains(fs)))
                && (fe == null || (f.EngineSpec != null && f.EngineSpec.Contains(fe)))
                && (fy == null || ((f.YearFrom == null || f.YearFrom <= fy)
                                   && (f.YearTo == null || f.YearTo >= fy)))));
        }

        if (query.SupplierId.HasValue)
            q = q.Where(p => db.PartSuppliers.Any(s => s.PartId == p.Id
                && s.SupplierId == query.SupplierId.Value));

        switch (query.StockScope)
        {
            case "in":
                q = q.Where(p => db.Stocks.Where(s => s.PartId == p.Id)
                    .Sum(s => (decimal?)(s.Qty - s.LockedQty)) > 0);
                break;
            case "out":
                q = q.Where(p => (db.Stocks.Where(s => s.PartId == p.Id)
                    .Sum(s => (decimal?)(s.Qty - s.LockedQty)) ?? 0m) <= 0);
                break;
            case "low":
                q = q.Where(p => p.StockLower > 0
                    && (db.Stocks.Where(s => s.PartId == p.Id)
                        .Sum(s => (decimal?)(s.Qty - s.LockedQty)) ?? 0m) <= p.StockLower);
                break;
        }

        return q;
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private IQueryable<JoinedPart> JoinNames(IQueryable<Part> query) =>
        query.Select(p => new JoinedPart
        {
            Part = p,
            FamilyName = db.PartFamilies.Where(f => f.Id == p.FamilyId)
                .Select(f => f.Name).FirstOrDefault(),
            CategoryName = db.PartCategories.Where(c => c.Id == p.CategoryId)
                .Select(c => c.Name).FirstOrDefault(),
        });

    private async Task EnrichRowsAsync(List<PartArchiveRow> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return;
        var ids = rows.Select(r => r.Id).ToList();

        var codes = await db.PartCodes.AsNoTracking()
            .Where(c => ids.Contains(c.PartId)).OrderBy(c => c.Id)
            .Select(c => new { c.PartId, c.Code }).ToListAsync(ct);
        var codeGroups = codes.GroupBy(c => c.PartId).ToDictionary(g => g.Key, g => g.Select(c => c.Code).ToList());

        var fitments = await db.PartFitments.AsNoTracking()
            .Where(f => ids.Contains(f.PartId)).OrderBy(f => f.Id)
            .Select(f => new
            {
                f.PartId, f.Brand, f.Series, f.YearFrom, f.YearTo, f.EngineSpec,
            }).ToListAsync(ct);
        var fitmentGroups = fitments.GroupBy(f => f.PartId)
            .ToDictionary(g => g.Key, g => g.Take(2).ToList());

        var images = await db.PartImages.AsNoTracking()
            .Where(i => ids.Contains(i.PartId))
            .OrderByDescending(i => i.IsMain).ThenBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => new { i.PartId, i.Url }).ToListAsync(ct);
        var imageGroups = images.GroupBy(i => i.PartId).ToDictionary(g => g.Key, g => g.ToList());

        var supplierCounts = await db.PartSuppliers.AsNoTracking()
            .Where(s => ids.Contains(s.PartId))
            .GroupBy(s => s.PartId)
            .Select(g => new { PartId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PartId, x => x.Count, ct);

        var stocks = await db.Stocks.AsNoTracking()
            .Where(s => ids.Contains(s.PartId))
            .GroupBy(s => s.PartId)
            .Select(g => new { PartId = g.Key, Qty = g.Sum(s => s.Qty - s.LockedQty) })
            .ToDictionaryAsync(x => x.PartId, x => x.Qty, ct);

        var priceMap = await PricingResolver.ResolvePartsAsync(db, ids, store.StoreId,
            DateOnly.FromDateTime(DateTime.Today), ct);

        foreach (var row in rows)
        {
            if (codeGroups.TryGetValue(row.Id, out var codeList))
            {
                row.CodeCount = codeList.Count;
                row.CodeSummary = string.Join(" / ", codeList.Take(3));
            }
            if (fitmentGroups.TryGetValue(row.Id, out var fitList))
            {
                row.FitmentSummary = string.Join("；", fitList.Select(f =>
                {
                    var range = f.YearFrom.HasValue || f.YearTo.HasValue
                        ? $" {f.YearFrom?.ToString() ?? ""}-{f.YearTo?.ToString() ?? ""}".TrimEnd('-')
                        : "";
                    return $"{f.Brand} {f.Series}{range} {f.EngineSpec}".Trim();
                }));
            }
            if (imageGroups.TryGetValue(row.Id, out var imgs))
            {
                row.ImageCount = imgs.Count;
                row.MainImageUrl = imgs[0].Url;
            }
            row.SupplierCount = supplierCounts.GetValueOrDefault(row.Id);
            row.StockQty = stocks.GetValueOrDefault(row.Id);
            if (priceMap.TryGetValue(row.Id, out var price))
            {
                row.RetailPrice = price.RetailPrice;
                row.WholesalePrice = price.WholesalePrice;
                row.MemberPrice = price.MemberPrice;
                row.MinSalePrice = price.MinSalePrice;
            }
        }
    }

    private static PartArchiveRow MapRow(Part p, string? familyName, string? categoryName) => new()
    {
        Id = p.Id,
        PartNo = p.PartNo,
        Name = p.Name,
        Alias = p.Alias,
        FamilyId = p.FamilyId,
        FamilyName = familyName,
        CategoryId = p.CategoryId,
        CategoryName = categoryName,
        PinyinCode = p.PinyinCode,
        Brand = p.Brand,
        QualityGrade = p.QualityGrade,
        Spec = p.Spec,
        Origin = p.Origin,
        Unit = p.Unit,
        PurchaseUnit = p.PurchaseUnit,
        ConversionRate = p.ConversionRate,
        MinSaleUnit = p.MinSaleUnit,
        Barcode = p.Barcode,
        PurchasePrice = p.PurchasePrice,
        RetailPrice = p.RetailPrice,
        WholesalePrice = p.WholesalePrice,
        MemberPrice = p.MemberPrice,
        StockLower = p.StockLower,
        StockUpper = p.StockUpper,
        SerialManaged = p.SerialManaged,
        BatchManaged = p.BatchManaged,
        ShelfLifeMonths = p.ShelfLifeMonths,
        WarrantyMonth = p.WarrantyMonth,
        WarrantyKm = p.WarrantyKm,
        FitmentUniversal = p.FitmentUniversal,
        IsActive = p.IsActive,
        Remark = p.Remark,
    };

    private static int SafeSeq(string raw) => int.TryParse(raw, out var n) ? n : 0;

    private sealed class JoinedPart
    {
        public Part Part { get; init; } = null!;
        public string? FamilyName { get; init; }
        public string? CategoryName { get; init; }
    }
}
