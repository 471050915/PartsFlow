using System.Globalization;
using MiniExcelLibs;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.MasterData;

namespace PartsFlow.Application.Services;

public record SavePartCodeInput(string Code, string? CodeType = null, string? Note = null);

public record SavePartFitmentInput(string? Brand = null, string? Series = null,
    int? YearFrom = null, int? YearTo = null, string? EngineSpec = null,
    string? Config = null, string? Note = null);

public record SavePartSupplierInput(long SupplierId, string? SupplierPartNo = null,
    decimal? SupplyPrice = null, bool? TaxIncluded = null, int? LeadDays = null,
    decimal? Moq = null, bool? IsPrimary = null, string? Remark = null);

public record SavePartArchiveInput(
    string? PartNo, string Name, string? Alias = null, string? FamilyName = null, long? CategoryId = null,
    string? PinyinCode = null, string? Brand = null, string? QualityGrade = null, string? Spec = null,
    string? Origin = null, string? Unit = null, string? PurchaseUnit = null, decimal? ConversionRate = null,
    string? MinSaleUnit = null, string? Barcode = null, decimal? PurchasePrice = null,
    decimal? RetailPrice = null, decimal? WholesalePrice = null, decimal? MemberPrice = null,
    int? StockLower = null, int? StockUpper = null, bool? SerialManaged = null, bool? BatchManaged = null,
    int? ShelfLifeMonths = null, int? WarrantyMonth = null, int? WarrantyKm = null,
    bool? FitmentUniversal = null, bool? IsActive = null, string? Remark = null,
    List<SavePartCodeInput>? Codes = null, List<SavePartFitmentInput>? Fitments = null,
    List<SavePartSupplierInput>? Suppliers = null);

public record SavePartCategoryInput(string? Code, string Name, long? ParentId = null,
    int? Sort = null, bool? IsActive = null);

public record PartImportErrorRow(int Row, string? PartNo, string Message);

public record PartImportResult(int Total, int Success, int Failed, List<PartImportErrorRow> Errors);

public class PartArchiveAppService(IPartArchiveRepository repo, IMasterDataRepository masterRepo,
    IStoreContext store, IUnitOfWork uow)
{
    private static readonly string[] CodeTypes =
        ["oe", "interchange", "brand", "alias", "barcode", "supplier", "custom"];

    private static readonly Dictionary<string, string> QualityLabels = new()
    {
        ["original"] = "原厂件",
        ["brand"] = "品牌件",
        ["aftermarket"] = "副厂件",
        ["used"] = "拆车件",
        ["reman"] = "再制造件",
    };

    private const string HPartNo = "配件编码(留空自动生成)";
    private const string HName = "通用名称*";
    private const string HAlias = "别名";
    private const string HCategory = "分类(如 底盘系统/制动)";
    private const string HFamily = "所属主档(留空按通用名称归组)";
    private const string HBrand = "品牌";
    private const string HQuality = "品质等级(原厂/品牌/副厂/拆车/再制造)";
    private const string HSpec = "规格型号";
    private const string HUnit = "单位";
    private const string HBarcode = "条码";
    private const string HCodes = "OE号/编码(多条用;分隔)";
    private const string HFitments = "适用车型(品牌|车系|起|止|排量|配置|备注;多条用;分隔)";
    private const string HRetail = "零售价";
    private const string HMember = "会员价";
    private const string HWholesale = "批发价";
    private const string HPurchase = "参考进价";
    private const string HStockLower = "库存下限";
    private const string HStockUpper = "库存上限";
    private const string HSerial = "序列号管理(是/否)";
    private const string HShelfLife = "保质期(月)";
    private const string HSupplier = "主供应商";
    private const string HSupplyPrice = "供货价";
    private const string HOrigin = "产地";
    private const string HRemark = "备注";

    private static readonly string[] ExportHeaders =
    [
        HPartNo, HName, HAlias, HCategory, HFamily, HBrand, HQuality, HSpec, HUnit, HBarcode,
        HCodes, HFitments, HRetail, HMember, HWholesale, HPurchase, HStockLower, HStockUpper,
        HSerial, HShelfLife, HSupplier, HSupplyPrice, HOrigin, HRemark,
    ];

    // ===== 分类 =====

    public async Task<List<PartCategoryRow>> ListCategoriesAsync(bool includeInactive,
        CancellationToken ct = default)
    {
        var list = await repo.ListCategoriesAsync(includeInactive, ct);
        return list.Select(MapCategory).ToList();
    }

    public async Task<PartCategoryRow> SaveCategoryAsync(long? id, SavePartCategoryInput input,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("分类名称必填");
        if (input.Name.Trim().Length > 64) throw new DomainException("分类名称不能超过 64 字");

        PartCategory category;
        if (id.HasValue)
        {
            category = await repo.GetCategoryAsync(id.Value, ct)
                ?? throw new DomainException($"分类 {id} 不存在");
            category.Name = input.Name.Trim();
            if (!string.IsNullOrWhiteSpace(input.Code))
            {
                var code = input.Code.Trim();
                if (await repo.CategoryCodeExistsAsync(code, id, ct))
                    throw new DomainException($"分类编码 {code} 已存在");
                category.Code = code;
            }
            if (input.Sort.HasValue) category.Sort = input.Sort.Value;
            if (input.IsActive.HasValue) category.IsActive = input.IsActive.Value;
        }
        else
        {
            PartCategory? parent = null;
            if (input.ParentId.HasValue)
            {
                parent = await repo.GetCategoryAsync(input.ParentId.Value, ct)
                    ?? throw new DomainException($"上级分类 {input.ParentId} 不存在");
                if (parent.Level >= 3) throw new DomainException("分类最多支持三级");
            }
            var code = input.Code?.Trim();
            if (string.IsNullOrWhiteSpace(code)) code = await NextCategoryCodeAsync(parent, ct);
            if (await repo.CategoryCodeExistsAsync(code, null, ct))
                throw new DomainException($"分类编码 {code} 已存在");
            category = new PartCategory
            {
                ParentId = parent?.Id,
                Code = code,
                Name = input.Name.Trim(),
                Level = (parent?.Level ?? 0) + 1,
                Sort = input.Sort ?? 0,
                IsActive = input.IsActive ?? true,
            };
            await repo.AddCategoryAsync(category, ct);
        }

        await uow.SaveChangesAsync(ct);
        return MapCategory(category);
    }

    private async Task<string> NextCategoryCodeAsync(PartCategory? parent, CancellationToken ct)
    {
        var all = await repo.ListCategoriesAsync(true, ct);
        if (parent is null)
        {
            var siblings = all.Where(c => c.ParentId == null).ToList();
            var max = siblings.Select(c => int.TryParse(c.Code, out var n) ? n : 0)
                .DefaultIfEmpty(0).Max();
            return (max + 1).ToString("D2");
        }
        var seq = all.Count(c => c.ParentId == parent.Id) + 1;
        while (true)
        {
            var code = parent.Code + seq.ToString("D2");
            if (all.All(c => c.Code != code)) return code;
            seq++;
        }
    }

    // ===== 查询 =====

    public async Task<PagedResult<PartArchiveRow>> QueryAsync(PartArchiveQuery query,
        CancellationToken ct = default)
    {
        var categories = await repo.ListCategoriesAsync(true, ct);
        var ids = query.CategoryId.HasValue
            ? DescendantIds(categories, query.CategoryId.Value)
            : null;
        var result = await repo.QueryAsync(query, ids, ct);
        ApplyCategoryPaths(result.Rows, categories);
        return result;
    }

    public async Task<PartArchiveDetail?> GetDetailAsync(long id, CancellationToken ct = default)
    {
        var detail = await repo.GetDetailAsync(id, ct);
        if (detail is null) return null;
        var categories = await repo.ListCategoriesAsync(true, ct);
        ApplyCategoryPaths([detail.Part], categories);
        var prices = await masterRepo.GetEffectivePartPricesAsync([id], store.StoreId,
            DateOnly.FromDateTime(DateTime.Today), ct);
        if (prices.TryGetValue(id, out var effective))
        {
            detail.Part.RetailPrice = effective.RetailPrice;
            detail.Part.WholesalePrice = effective.WholesalePrice;
            detail.Part.MemberPrice = effective.MemberPrice;
            detail.Part.MinSalePrice = effective.MinSalePrice;
        }
        var policies = await masterRepo.ListPartPricePoliciesAsync(id, ct);
        var storeNames = (await masterRepo.ListAllStoresAsync(ct)).ToDictionary(s => s.Id, s => s.Name);
        detail.PricePolicies = policies.Select(p => new PartPricePolicyRow
        {
            Id = p.Id, PartId = p.PartId, StoreId = p.StoreId,
            StoreName = p.StoreId == 0
                ? "全网默认"
                : storeNames.GetValueOrDefault(p.StoreId, $"门店#{p.StoreId}"),
            RetailPrice = p.RetailPrice, WholesalePrice = p.WholesalePrice,
            MemberPrice = p.MemberPrice, MinSalePrice = p.MinSalePrice,
            EffectiveFrom = p.EffectiveFrom, IsActive = p.IsActive, Remark = p.Remark,
        }).ToList();
        return detail;
    }

    public async Task<List<SupplierOptionRow>> ListSuppliersAsync(CancellationToken ct = default) =>
        await repo.ListSupplierOptionsAsync(ct);

    public async Task<List<string>> ListBrandsAsync(CancellationToken ct = default) =>
        await repo.ListBrandsAsync(ct);

    // ===== 保存 =====

    public async Task<PartArchiveDetail> CreateAsync(SavePartArchiveInput input,
        CancellationToken ct = default)
    {
        var part = new Part();
        await ApplyScalarsAsync(part, input, true, ct);
        await ApplyFamilyAsync(part, input, ct);
        foreach (var code in BuildCodes(input.Codes)) part.Codes.Add(code);
        foreach (var fitment in BuildFitments(input.Fitments)) part.Fitments.Add(fitment);
        foreach (var supplier in await BuildSuppliersAsync(input.Suppliers, ct))
            part.PartSuppliers.Add(supplier);

        await repo.AddPartAsync(part, ct);
        await uow.SaveChangesAsync(ct);
        return (await GetDetailAsync(part.Id, ct))!;
    }

    public async Task<PartArchiveDetail> UpdateAsync(long id, SavePartArchiveInput input,
        CancellationToken ct = default)
    {
        var part = await repo.GetPartAsync(id, ct)
            ?? throw new DomainException($"配件 {id} 不存在");
        await ApplyScalarsAsync(part, input, false, ct);
        await ApplyFamilyAsync(part, input, ct);
        await repo.ReplaceCodesAsync(id, BuildCodes(input.Codes), ct);
        await repo.ReplaceFitmentsAsync(id, BuildFitments(input.Fitments), ct);
        await repo.ReplaceSuppliersAsync(id, await BuildSuppliersAsync(input.Suppliers, ct), ct);
        await uow.SaveChangesAsync(ct);
        return (await GetDetailAsync(id, ct))!;
    }

    private async Task ApplyScalarsAsync(Part part, SavePartArchiveInput input, bool create,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("配件名称必填");
        if (input.Name.Trim().Length > 128) throw new DomainException("配件名称不能超过 128 字");

        part.Name = input.Name.Trim();
        part.Alias = TrimOrNull(input.Alias, 200, "别名");
        part.PinyinCode = TrimOrNull(input.PinyinCode, 32, "拼音码");
        part.Brand = TrimOrNull(input.Brand, 64, "品牌");
        part.QualityGrade = NormalizeQuality(input.QualityGrade);
        part.Spec = TrimOrNull(input.Spec, 128, "规格");
        part.Origin = TrimOrNull(input.Origin, 32, "产地");
        part.Unit = string.IsNullOrWhiteSpace(input.Unit) ? "个" : input.Unit.Trim();
        if (part.Unit.Length > 8) throw new DomainException("单位不能超过 8 字");
        part.PurchaseUnit = TrimOrNull(input.PurchaseUnit, 8, "采购单位");
        part.MinSaleUnit = TrimOrNull(input.MinSaleUnit, 8, "最小销售单位");
        part.ConversionRate = input.ConversionRate is > 0 ? input.ConversionRate.Value : 1m;
        part.Barcode = TrimOrNull(input.Barcode, 32, "条码");
        part.Remark = TrimOrNull(input.Remark, 512, "备注");
        part.StockLower = Math.Max(0, input.StockLower ?? part.StockLower);
        part.StockUpper = Math.Max(0, input.StockUpper ?? part.StockUpper);
        part.SerialManaged = input.SerialManaged ?? part.SerialManaged;
        part.BatchManaged = input.BatchManaged ?? part.BatchManaged;
        part.ShelfLifeMonths = input.ShelfLifeMonths ?? part.ShelfLifeMonths;
        part.WarrantyMonth = input.WarrantyMonth ?? part.WarrantyMonth;
        part.WarrantyKm = input.WarrantyKm ?? part.WarrantyKm;
        part.FitmentUniversal = input.FitmentUniversal ?? part.FitmentUniversal;
        if (create) part.IsActive = input.IsActive ?? true;
        else if (input.IsActive.HasValue)
        {
            if (!input.IsActive.Value && part.IsActive)
            {
                var blocks = await masterRepo.GetPartDeactivationBlocksAsync(part.Id, ct);
                if (blocks.Count > 0)
                    throw new DomainException($"配件存在业务占用，不能停用：{string.Join("；", blocks)}");
            }
            part.IsActive = input.IsActive.Value;
        }

        ValidatePrices(input);

        var partNo = input.PartNo?.Trim();
        if (create && string.IsNullOrEmpty(partNo)) partNo = await repo.NextPartNoAsync(ct);
        if (!string.IsNullOrEmpty(partNo) && (create || partNo != part.PartNo))
        {
            if (partNo.Length > 32) throw new DomainException("配件编码不能超过 32 字");
            if (await repo.PartNoExistsAsync(partNo, create ? null : part.Id, ct))
                throw new DomainException($"配件编码 {partNo} 已存在");
            part.PartNo = partNo;
        }

        if (part.Barcode is not null
            && await repo.BarcodeExistsAsync(part.Barcode, create ? null : part.Id, ct))
            throw new DomainException($"条码 {part.Barcode} 已被其他配件使用");

        var categoryId = input.CategoryId;
        if (categoryId.HasValue)
        {
            _ = await repo.GetCategoryAsync(categoryId.Value, ct)
                ?? throw new DomainException($"分类 {categoryId} 不存在");
        }
        else if (create)
        {
            var categories = await repo.ListCategoriesAsync(true, ct);
            categoryId = categories.FirstOrDefault(c => c.Code == "99")?.Id;
        }
        part.CategoryId = categoryId;

        part.PurchasePrice = input.PurchasePrice ?? part.PurchasePrice;
        part.RetailPrice = input.RetailPrice ?? part.RetailPrice;
        part.WholesalePrice = input.WholesalePrice ?? part.WholesalePrice;
        part.MemberPrice = input.MemberPrice ?? part.MemberPrice;
    }

    private async Task ApplyFamilyAsync(Part part, SavePartArchiveInput input, CancellationToken ct)
    {
        var familyName = string.IsNullOrWhiteSpace(input.FamilyName)
            ? part.Name
            : input.FamilyName.Trim();
        if (familyName.Length > 128) throw new DomainException("主档名称不能超过 128 字");

        var family = await repo.FindFamilyAsync(familyName, part.CategoryId, ct);
        if (family is null)
        {
            family = new PartFamily
            {
                FamilyNo = await repo.NextFamilyNoAsync(ct),
                Name = familyName,
                Alias = part.Alias,
                CategoryId = part.CategoryId,
                BaseUnit = part.Unit,
                Spec = part.Spec,
                Status = true,
            };
            await repo.AddFamilyAsync(family, ct);
        }
        else if (string.IsNullOrWhiteSpace(family.Alias) && !string.IsNullOrWhiteSpace(part.Alias))
        {
            family.Alias = part.Alias;
        }
        part.Family = family;
    }

    private static List<PartCode> BuildCodes(IEnumerable<SavePartCodeInput>? inputs)
    {
        var result = new List<PartCode>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in inputs ?? [])
        {
            var code = input.Code?.Trim();
            if (string.IsNullOrEmpty(code)) continue;
            if (code.Length > 64) throw new DomainException($"编码 {code} 超过 64 字");
            if (!seen.Add(code)) continue;
            var type = string.IsNullOrWhiteSpace(input.CodeType)
                ? "oe"
                : input.CodeType.Trim().ToLowerInvariant();
            if (!CodeTypes.Contains(type)) throw new DomainException($"未知编码类型：{input.CodeType}");
            result.Add(new PartCode
            {
                Code = code,
                CodeType = type,
                Note = TrimOrNull(input.Note, 128, "编码备注"),
            });
            if (result.Count > 50) throw new DomainException("单个配件最多维护 50 个编码");
        }
        return result;
    }

    private static List<PartFitment> BuildFitments(IEnumerable<SavePartFitmentInput>? inputs)
    {
        var result = new List<PartFitment>();
        foreach (var input in inputs ?? [])
        {
            var brand = TrimOrNull(input.Brand, 64, "适配品牌");
            var series = TrimOrNull(input.Series, 64, "适配车系");
            var engine = TrimOrNull(input.EngineSpec, 32, "排量");
            var config = TrimOrNull(input.Config, 64, "配置");
            var note = TrimOrNull(input.Note, 200, "适配备注");
            if (brand is null && series is null && engine is null && config is null && note is null)
                continue;
            if (input.YearFrom is < 1900 or > 2100 || input.YearTo is < 1900 or > 2100)
                throw new DomainException("适配年款需在 1900-2100 之间");
            if (input.YearFrom.HasValue && input.YearTo.HasValue && input.YearFrom > input.YearTo)
                throw new DomainException("适配年款的起止年份颠倒");
            result.Add(new PartFitment
            {
                Brand = brand,
                Series = series,
                YearFrom = input.YearFrom,
                YearTo = input.YearTo,
                EngineSpec = engine,
                Config = config,
                Note = note,
            });
            if (result.Count > 100) throw new DomainException("单个配件最多维护 100 条适配车型");
        }
        return result;
    }

    private async Task<List<PartSupplier>> BuildSuppliersAsync(
        IEnumerable<SavePartSupplierInput>? inputs, CancellationToken ct)
    {
        var list = inputs?.ToList() ?? [];
        if (list.Count == 0) return [];
        if (list.Count > 20) throw new DomainException("单个配件最多维护 20 个供货关系");
        if (list.Select(s => s.SupplierId).Distinct().Count() != list.Count)
            throw new DomainException("供货关系中的供应商重复");
        if (list.Count(s => s.IsPrimary == true) > 1)
            throw new DomainException("一个配件只能设置一个主供供应商");

        var options = await repo.ListSupplierOptionsAsync(ct);
        var valid = options.Select(o => o.Id).ToHashSet();
        var result = new List<PartSupplier>();
        foreach (var input in list)
        {
            if (!valid.Contains(input.SupplierId))
                throw new DomainException($"供应商 {input.SupplierId} 不存在");
            if (input.SupplyPrice is < 0) throw new DomainException("供货价不能为负");
            if (input.LeadDays is < 0) throw new DomainException("货期不能为负");
            if (input.Moq is < 0) throw new DomainException("最小起订量不能为负");
            result.Add(new PartSupplier
            {
                SupplierId = input.SupplierId,
                SupplierPartNo = TrimOrNull(input.SupplierPartNo, 64, "供应商件号"),
                SupplyPrice = input.SupplyPrice,
                TaxIncluded = input.TaxIncluded ?? true,
                LeadDays = input.LeadDays,
                Moq = input.Moq,
                IsPrimary = input.IsPrimary ?? false,
                Remark = TrimOrNull(input.Remark, 256, "供货备注"),
            });
        }
        return result;
    }

    // ===== 图片 =====

    public async Task<PartImageRow> AddImageAsync(long partId, string url, string? fileName,
        bool setMain, CancellationToken ct = default)
    {
        _ = await repo.GetPartAsync(partId, ct) ?? throw new DomainException($"配件 {partId} 不存在");
        var images = await repo.ListImagesAsync(partId, ct);
        var isMain = setMain || images.Count == 0;
        if (isMain) await repo.ClearMainImagesAsync(partId, null, ct);
        var image = new PartImage
        {
            PartId = partId,
            Url = url,
            FileName = fileName,
            IsMain = isMain,
            SortOrder = images.Count,
        };
        await repo.AddImageAsync(image, ct);
        await uow.SaveChangesAsync(ct);
        return new PartImageRow
        {
            Id = image.Id, Url = image.Url, FileName = image.FileName,
            IsMain = image.IsMain, SortOrder = image.SortOrder,
        };
    }

    public async Task<PartImageRow?> RemoveImageAsync(long partId, long imageId,
        CancellationToken ct = default)
    {
        var image = await repo.GetImageAsync(partId, imageId, ct);
        if (image is null) return null;
        var removed = new PartImageRow
        {
            Id = image.Id, Url = image.Url, FileName = image.FileName,
            IsMain = image.IsMain, SortOrder = image.SortOrder,
        };
        await repo.RemoveImageAsync(image, ct);
        if (image.IsMain)
        {
            var rest = (await repo.ListImagesAsync(partId, ct)).Where(i => i.Id != imageId).ToList();
            if (rest.Count > 0)
            {
                rest[0].IsMain = true;
                await uow.SaveChangesAsync(ct);
            }
            else
            {
                await uow.SaveChangesAsync(ct);
            }
        }
        else
        {
            await uow.SaveChangesAsync(ct);
        }
        return removed;
    }

    public async Task SetMainImageAsync(long partId, long imageId, CancellationToken ct = default)
    {
        var image = await repo.GetImageAsync(partId, imageId, ct)
            ?? throw new DomainException($"图片 {imageId} 不存在");
        await repo.ClearMainImagesAsync(partId, imageId, ct);
        image.IsMain = true;
        await uow.SaveChangesAsync(ct);
    }

    // ===== 导入 / 导出 =====

    public async Task<byte[]> BuildTemplateAsync(CancellationToken ct = default)
    {
        var rows = new List<Dictionary<string, object?>>
        {
            ExportHeaders.ToDictionary(h => h, _ => (object?)""),
        };
        using var stream = new MemoryStream();
        MiniExcel.SaveAs(stream, rows, printHeader: true, sheetName: "配件导入", excelType: ExcelType.XLSX);
        return stream.ToArray();
    }

    public async Task<PartImportResult> ImportAsync(Stream stream, CancellationToken ct = default)
    {
        List<object> rawRows;
        try
        {
            rawRows = MiniExcel.Query(stream, useHeaderRow: true).Cast<object>().ToList();
        }
        catch (Exception ex)
        {
            throw new DomainException($"Excel 解析失败：{ex.Message}");
        }

        var errors = new List<PartImportErrorRow>();
        if (rawRows.Count == 0) return new PartImportResult(0, 0, 0, errors);

        var categories = await repo.ListCategoriesAsync(true, ct);
        var fallbackCategory = categories.FirstOrDefault(c => c.Code == "99") ?? categories.FirstOrDefault();
        var suppliers = await repo.ListSupplierOptionsAsync(ct);
        var supplierByName = suppliers.ToDictionary(s => s.Name, s => s.Id, StringComparer.OrdinalIgnoreCase);
        var partNos = await repo.ListPartNosAsync(ct);
        var barcodes = await repo.ListBarcodesAsync(ct);
        var nextPartNo = await repo.NextPartNoAsync(ct);
        var nextFamilyNo = await repo.NextFamilyNoAsync(ct);
        var familyCache = new Dictionary<string, PartFamily>(StringComparer.Ordinal);

        var parts = new List<Part>();
        var total = 0;
        var success = 0;

        for (var i = 0; i < rawRows.Count; i++)
        {
            var rowNo = i + 2;
            var row = ToRow(rawRows[i]);
            if (row.Values.All(v => string.IsNullOrWhiteSpace(Text(v)))) continue;
            total++;

            string? partNoInRow = null;
            var addedPartNo = false;
            try
            {
                var name = Text(Get(row, "通用名称"));
                if (string.IsNullOrWhiteSpace(name)) throw new DomainException("通用名称必填");
                if (name.Length > 128) throw new DomainException("通用名称超过 128 字");

                var category = ResolveCategory(Text(Get(row, "分类")), categories, fallbackCategory);
                var familyName = Text(Get(row, "所属主档"));
                if (string.IsNullOrWhiteSpace(familyName)) familyName = name;

                var partNo = Text(Get(row, "配件编码"));
                if (string.IsNullOrWhiteSpace(partNo))
                {
                    while (partNos.Contains(nextPartNo)) nextPartNo = BumpNumber(nextPartNo);
                    partNo = nextPartNo;
                    nextPartNo = BumpNumber(nextPartNo);
                }
                partNoInRow = partNo;
                if (partNo.Length > 32) throw new DomainException($"配件编码 {partNo} 超过 32 字");
                if (!partNos.Add(partNo)) throw new DomainException($"配件编码 {partNo} 已存在");
                addedPartNo = true;

                var barcode = Text(Get(row, "条码"));
                if (!string.IsNullOrWhiteSpace(barcode))
                {
                    if (barcode.Length > 32) throw new DomainException($"条码 {barcode} 超过 32 字");
                    if (!barcodes.Add(barcode)) throw new DomainException($"条码 {barcode} 已存在");
                }

                var part = new Part
                {
                    PartNo = partNo,
                    Name = name,
                    Alias = NullIfEmpty(Text(Get(row, "别名"))),
                    CategoryId = category.Id,
                    Brand = NullIfEmpty(Text(Get(row, "品牌"))),
                    QualityGrade = NormalizeQuality(Text(Get(row, "品质等级"))),
                    Spec = NullIfEmpty(Text(Get(row, "规格型号"))),
                    Unit = NullIfEmpty(Text(Get(row, "单位"))) ?? "个",
                    Barcode = NullIfEmpty(barcode),
                    Origin = NullIfEmpty(Text(Get(row, "产地"))),
                    RetailPrice = Dec(Get(row, "零售价"), rowNo, "零售价"),
                    MemberPrice = Dec(Get(row, "会员价"), rowNo, "会员价"),
                    WholesalePrice = Dec(Get(row, "批发价"), rowNo, "批发价"),
                    PurchasePrice = Dec(Get(row, "参考进价"), rowNo, "参考进价"),
                    StockLower = Int(Get(row, "库存下限"), rowNo, "库存下限") ?? 0,
                    StockUpper = Int(Get(row, "库存上限"), rowNo, "库存上限") ?? 0,
                    SerialManaged = YesNo(Get(row, "序列号管理")),
                    ShelfLifeMonths = Int(Get(row, "保质期"), rowNo, "保质期"),
                    Remark = NullIfEmpty(Text(Get(row, "备注"))),
                    IsActive = true,
                };

                var familyKey = familyName + "\u0001" + category.Id;
                if (!familyCache.TryGetValue(familyKey, out var family))
                {
                    family = await repo.FindFamilyAsync(familyName, category.Id, ct);
                    if (family is null)
                    {
                        family = new PartFamily
                        {
                            FamilyNo = nextFamilyNo,
                            Name = familyName,
                            Alias = part.Alias,
                            CategoryId = category.Id,
                            BaseUnit = part.Unit,
                            Spec = part.Spec,
                            Status = true,
                        };
                        nextFamilyNo = BumpNumber(nextFamilyNo);
                        await repo.AddFamilyAsync(family, ct);
                    }
                    familyCache[familyKey] = family;
                }
                part.Family = family;

                foreach (var code in SplitMulti(Text(Get(row, "OE号/编码"))))
                    part.Codes.Add(new PartCode { Code = code, CodeType = "oe" });

                foreach (var entry in SplitMulti(Text(Get(row, "适用车型"))))
                {
                    if (entry.Equals("通用", StringComparison.OrdinalIgnoreCase)
                        || entry.Equals("通用件", StringComparison.OrdinalIgnoreCase))
                    {
                        part.FitmentUniversal = true;
                        continue;
                    }
                    var fields = entry.Split(['|', '｜'], StringSplitOptions.TrimEntries);
                    if (fields.Length < 2)
                        throw new DomainException($"适用车型格式错误：{entry}（应为 品牌|车系|起|止|排量|配置|备注）");
                    part.Fitments.Add(new PartFitment
                    {
                        Brand = NullIfEmpty(fields.ElementAtOrDefault(0)),
                        Series = NullIfEmpty(fields.ElementAtOrDefault(1)),
                        YearFrom = ParseYear(fields.ElementAtOrDefault(2), rowNo, entry),
                        YearTo = ParseYear(fields.ElementAtOrDefault(3), rowNo, entry),
                        EngineSpec = NullIfEmpty(fields.ElementAtOrDefault(4)),
                        Config = NullIfEmpty(fields.ElementAtOrDefault(5)),
                        Note = NullIfEmpty(fields.ElementAtOrDefault(6)),
                    });
                }

                var supplierName = Text(Get(row, "主供应商"));
                if (!string.IsNullOrWhiteSpace(supplierName))
                {
                    if (!supplierByName.TryGetValue(supplierName, out var supplierId))
                        throw new DomainException($"供应商“{supplierName}”不存在，请先在基础资料中维护");
                    part.PartSuppliers.Add(new PartSupplier
                    {
                        SupplierId = supplierId,
                        SupplyPrice = Dec(Get(row, "供货价"), rowNo, "供货价"),
                        IsPrimary = true,
                        TaxIncluded = true,
                    });
                }

                parts.Add(part);
                success++;
            }
            catch (Exception ex)
            {
                if (addedPartNo && partNoInRow is not null) partNos.Remove(partNoInRow);
                errors.Add(new PartImportErrorRow(rowNo, partNoInRow, ex.Message));
                success = Math.Max(0, success);
            }
        }

        if (parts.Count > 0)
        {
            try
            {
                await repo.AddPartsAsync(parts, ct);
                await uow.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                throw new DomainException($"导入保存失败：{ex.Message}");
            }
        }

        return new PartImportResult(total, parts.Count, total - parts.Count, errors);
    }

    public async Task<byte[]> ExportAsync(PartArchiveQuery query, bool includeCost,
        CancellationToken ct = default)
    {
        var categories = await repo.ListCategoriesAsync(true, ct);
        var ids = query.CategoryId.HasValue ? DescendantIds(categories, query.CategoryId.Value) : null;
        var rows = await repo.QueryForExportAsync(query, ids, ct);
        ApplyCategoryPaths(rows, categories);

        var dicts = rows.Select(row =>
        {
            var dict = new Dictionary<string, object?>
            {
                [HPartNo] = row.PartNo,
                [HName] = row.Name,
                [HAlias] = row.Alias,
                [HCategory] = row.CategoryPath,
                [HFamily] = row.FamilyName,
                [HBrand] = row.Brand,
                [HQuality] = QualityLabels.GetValueOrDefault(row.QualityGrade, row.QualityGrade),
                [HSpec] = row.Spec,
                [HUnit] = row.Unit,
                [HBarcode] = row.Barcode,
                [HCodes] = row.ExportCodes,
                [HFitments] = row.ExportFitments,
                [HRetail] = row.RetailPrice,
                [HMember] = row.MemberPrice,
                [HWholesale] = row.WholesalePrice,
                [HPurchase] = includeCost ? row.PurchasePrice : null,
                [HStockLower] = row.StockLower,
                [HStockUpper] = row.StockUpper,
                [HSerial] = row.SerialManaged ? "是" : "否",
                [HShelfLife] = row.ShelfLifeMonths,
                [HSupplier] = row.PrimarySupplierName,
                [HSupplyPrice] = includeCost ? row.PrimarySupplyPrice : null,
                [HOrigin] = row.Origin,
                [HRemark] = row.Remark,
            };
            return dict;
        }).ToList();

        using var stream = new MemoryStream();
        MiniExcel.SaveAs(stream, dicts, printHeader: true, sheetName: "配件档案", excelType: ExcelType.XLSX);
        return stream.ToArray();
    }

    // ===== 工具 =====

    private static void ApplyCategoryPaths(IEnumerable<PartArchiveRow> rows,
        IReadOnlyList<PartCategory> categories)
    {
        var byId = categories.ToDictionary(c => c.Id);
        var pathCache = new Dictionary<long, string>();

        string PathOf(long id)
        {
            if (pathCache.TryGetValue(id, out var cached)) return cached;
            var parts = new List<string>();
            var current = byId.GetValueOrDefault(id);
            var guard = 0;
            while (current is not null && guard++ < 10)
            {
                parts.Add(current.Name);
                current = current.ParentId is long pid ? byId.GetValueOrDefault(pid) : null;
            }
            parts.Reverse();
            var path = string.Join("/", parts);
            pathCache[id] = path;
            return path;
        }

        foreach (var row in rows)
            if (row.CategoryId is long categoryId)
                row.CategoryPath = PathOf(categoryId);
    }

    private static List<long> DescendantIds(IReadOnlyList<PartCategory> categories, long rootId)
    {
        var result = new List<long> { rootId };
        var queue = new Queue<long>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var child in categories.Where(c => c.ParentId == current))
            {
                if (result.Contains(child.Id)) continue;
                result.Add(child.Id);
                queue.Enqueue(child.Id);
            }
        }
        return result;
    }

    private static PartCategory ResolveCategory(string raw, IReadOnlyList<PartCategory> categories,
        PartCategory? fallback)
    {
        var text = raw.Trim();
        if (text.Length == 0)
            return fallback ?? throw new DomainException("配件分类不存在，请先维护分类");
        var normalized = text
            .Replace('＞', '/').Replace('>', '/').Replace('／', '/').Replace('\\', '/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        PartCategory? found = null;
        var level = categories.Where(c => c.ParentId == null).ToList();
        foreach (var segment in segments)
        {
            var pick = level.FirstOrDefault(c =>
                string.Equals(c.Name, segment, StringComparison.OrdinalIgnoreCase));
            if (pick is null) { found = null; break; }
            found = pick;
            level = categories.Where(c => c.ParentId == pick.Id).ToList();
        }
        if (found is not null) return found;

        var matches = categories.Where(c =>
            string.Equals(c.Name, text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 1) return matches[0];
        if (matches.Count > 1)
            throw new DomainException($"分类“{text}”存在重名，请填写完整路径（如 底盘系统/制动）");
        throw new DomainException($"分类“{text}”不存在");
    }

    private static Dictionary<string, object?> ToRow(object row)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (row is IDictionary<string, object?> map)
        {
            foreach (var kv in map) dict[kv.Key] = kv.Value;
            return dict;
        }
        foreach (var prop in row.GetType().GetProperties())
            dict[prop.Name] = prop.GetValue(row);
        return dict;
    }

    private static object? Get(IReadOnlyDictionary<string, object?> row, string header)
    {
        var target = NormalizeHeader(header);
        foreach (var kv in row)
            if (NormalizeHeader(kv.Key) == target) return kv.Value;
        return null;
    }

    private static string NormalizeHeader(string header)
    {
        var text = header.Replace("（", "(").Replace("）", ")");
        var bracket = text.IndexOf('(');
        if (bracket >= 0) text = text[..bracket];
        return text.Trim().TrimEnd('*').Replace(" ", "").Replace("　", "");
    }

    private static string Text(object? value) => value switch
    {
        null => "",
        string s => s.Trim(),
        double d => d.ToString("0.#######", CultureInfo.InvariantCulture),
        float f => f.ToString("0.#######", CultureInfo.InvariantCulture),
        decimal m => m.ToString("0.#######", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("yyyy-MM-dd"),
        bool b => b ? "是" : "否",
        _ => value.ToString()?.Trim() ?? "",
    };

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? TrimOrNull(string? value, int max, string field)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > max) throw new DomainException($"{field}不能超过 {max} 字");
        return text;
    }

    private static string NormalizeQuality(string? raw)
    {
        var value = raw?.Trim().ToLowerInvariant();
        return value switch
        {
            null or "" or "brand" or "品牌" or "品牌件" => "brand",
            "original" or "原厂" or "原厂件" => "original",
            "aftermarket" or "副厂" or "副厂件" => "aftermarket",
            "used" or "拆车" or "拆车件" => "used",
            "reman" or "再制造" or "再制造件" => "reman",
            _ => throw new DomainException($"未知品质等级：{raw}"),
        };
    }

    private static decimal? Dec(object? value, int row, string field)
    {
        var text = Text(value);
        if (text.Length == 0) return null;
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
            throw new DomainException($"第 {row} 行 {field} 不是有效数字：{text}");
        if (number < 0) throw new DomainException($"第 {row} 行 {field} 不能为负");
        return number;
    }

    private static int? Int(object? value, int row, string field)
    {
        var text = Text(value);
        if (text.Length == 0) return null;
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            throw new DomainException($"第 {row} 行 {field} 不是有效整数：{text}");
        return number;
    }

    private static int? ParseYear(string? raw, int row, string entry)
    {
        var text = raw?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var year)
            || year is < 1900 or > 2100)
            throw new DomainException($"第 {row} 行适车型年款无效：{entry}");
        return year;
    }

    private static bool YesNo(object? value)
    {
        var text = Text(value);
        return text is "是" or "Y" or "y" or "1" or "true" or "TRUE";
    }

    private static IEnumerable<string> SplitMulti(string raw) =>
        raw.Split([';', '；', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length > 0);

    private static string BumpNumber(string code)
    {
        var index = code.Length;
        while (index > 0 && char.IsDigit(code[index - 1])) index--;
        if (index == code.Length) return code + "1";
        var prefix = code[..index];
        var digits = code[index..];
        var next = long.Parse(digits) + 1;
        return prefix + next.ToString(new string('0', digits.Length));
    }

    private static void ValidatePrices(SavePartArchiveInput input)
    {
        if (input.PurchasePrice is < 0 || input.RetailPrice is < 0
            || input.WholesalePrice is < 0 || input.MemberPrice is < 0)
            throw new DomainException("价格不能为负");
        if (input.StockLower is < 0 || input.StockUpper is < 0)
            throw new DomainException("库存上下限不能为负");
    }

    private static PartCategoryRow MapCategory(PartCategory c) => new()
    {
        Id = c.Id, ParentId = c.ParentId, Code = c.Code, Name = c.Name,
        Level = c.Level, Sort = c.Sort, IsActive = c.IsActive,
    };
}
