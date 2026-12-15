namespace PartsFlow.Application.Abstractions;

public class PartArchiveQuery
{
    public string? Keyword { get; set; }
    public long? CategoryId { get; set; }
    public string? Brand { get; set; }
    public string? QualityGrade { get; set; }
    public string? FitmentBrand { get; set; }
    public string? FitmentSeries { get; set; }
    public int? FitmentYear { get; set; }
    public string? EngineSpec { get; set; }
    public long? SupplierId { get; set; }
    public string? StockScope { get; set; }
    public bool IncludeInactive { get; set; }
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 20;
}

public class PartCategoryRow
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public int Level { get; set; }
    public int Sort { get; set; }
    public bool IsActive { get; set; }
}

public class PartArchiveRow
{
    public long Id { get; set; }
    public string PartNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Alias { get; set; }
    public long? FamilyId { get; set; }
    public string? FamilyName { get; set; }
    public long? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public string? CategoryPath { get; set; }
    public string? PinyinCode { get; set; }
    public string? Brand { get; set; }
    public string QualityGrade { get; set; } = null!;
    public string? Spec { get; set; }
    public string? Origin { get; set; }
    public string Unit { get; set; } = null!;
    public string? PurchaseUnit { get; set; }
    public decimal ConversionRate { get; set; }
    public string? MinSaleUnit { get; set; }
    public string? Barcode { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? RetailPrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? MemberPrice { get; set; }
    public decimal? MinSalePrice { get; set; }
    public int StockLower { get; set; }
    public int StockUpper { get; set; }
    public decimal StockQty { get; set; }
    public bool SerialManaged { get; set; }
    public bool BatchManaged { get; set; }
    public int? ShelfLifeMonths { get; set; }
    public int? WarrantyMonth { get; set; }
    public int? WarrantyKm { get; set; }
    public bool FitmentUniversal { get; set; }
    public bool IsActive { get; set; }
    public string? Remark { get; set; }
    public string? MainImageUrl { get; set; }
    public int ImageCount { get; set; }
    public int CodeCount { get; set; }
    public string? CodeSummary { get; set; }
    public string? FitmentSummary { get; set; }
    public int SupplierCount { get; set; }
    public string? ExportCodes { get; set; }
    public string? ExportFitments { get; set; }
    public string? PrimarySupplierName { get; set; }
    public decimal? PrimarySupplyPrice { get; set; }
}

public class PartCodeRow
{
    public long Id { get; set; }
    public string Code { get; set; } = null!;
    public string CodeType { get; set; } = null!;
    public string? Note { get; set; }
}

public class PartFitmentRow
{
    public long Id { get; set; }
    public string? Brand { get; set; }
    public string? Series { get; set; }
    public int? YearFrom { get; set; }
    public int? YearTo { get; set; }
    public string? EngineSpec { get; set; }
    public string? Config { get; set; }
    public string? Note { get; set; }
}

public class PartSupplierRow
{
    public long Id { get; set; }
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = null!;
    public string? SupplierPartNo { get; set; }
    public decimal? SupplyPrice { get; set; }
    public bool TaxIncluded { get; set; }
    public int? LeadDays { get; set; }
    public decimal? Moq { get; set; }
    public bool IsPrimary { get; set; }
    public string? Remark { get; set; }
}

public class PartImageRow
{
    public long Id { get; set; }
    public string Url { get; set; } = null!;
    public string? FileName { get; set; }
    public bool IsMain { get; set; }
    public int SortOrder { get; set; }
}

public class PartStockRow
{
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = null!;
    public decimal Qty { get; set; }
    public decimal LockedQty { get; set; }
    public decimal Available { get; set; }
    public decimal? CostAmount { get; set; }
    public decimal? AvgCost { get; set; }
}

public class PartArchiveDetail
{
    public PartArchiveRow Part { get; set; } = null!;
    public List<PartCodeRow> Codes { get; set; } = [];
    public List<PartFitmentRow> Fitments { get; set; } = [];
    public List<PartSupplierRow> Suppliers { get; set; } = [];
    public List<PartImageRow> Images { get; set; } = [];
    public List<PartStockRow> Stocks { get; set; } = [];
    public List<PartPricePolicyRow> PricePolicies { get; set; } = [];
}

public class SupplierOptionRow
{
    public long Id { get; set; }
    public string Name { get; set; } = null!;
}

public interface IPartArchiveRepository
{
    Task<List<Domain.MasterData.PartCategory>> ListCategoriesAsync(bool includeInactive, CancellationToken ct = default);
    Task<Domain.MasterData.PartCategory?> GetCategoryAsync(long id, CancellationToken ct = default);
    Task<bool> CategoryCodeExistsAsync(string code, long? exceptId, CancellationToken ct = default);
    Task AddCategoryAsync(Domain.MasterData.PartCategory category, CancellationToken ct = default);

    Task<Domain.MasterData.PartFamily?> FindFamilyAsync(string name, long? categoryId, CancellationToken ct = default);
    Task AddFamilyAsync(Domain.MasterData.PartFamily family, CancellationToken ct = default);
    Task<string> NextFamilyNoAsync(CancellationToken ct = default);

    Task<Domain.MasterData.Part?> GetPartAsync(long id, CancellationToken ct = default);
    Task AddPartAsync(Domain.MasterData.Part part, CancellationToken ct = default);
    Task AddPartsAsync(IEnumerable<Domain.MasterData.Part> parts, CancellationToken ct = default);
    Task<bool> PartNoExistsAsync(string partNo, long? exceptId, CancellationToken ct = default);
    Task<bool> BarcodeExistsAsync(string barcode, long? exceptId, CancellationToken ct = default);
    Task<string> NextPartNoAsync(CancellationToken ct = default);
    Task<HashSet<string>> ListPartNosAsync(CancellationToken ct = default);
    Task<HashSet<string>> ListBarcodesAsync(CancellationToken ct = default);

    Task<List<Domain.MasterData.PartCode>> ListCodesAsync(long partId, CancellationToken ct = default);
    Task<List<Domain.MasterData.PartFitment>> ListFitmentsAsync(long partId, CancellationToken ct = default);
    Task<List<Domain.MasterData.PartSupplier>> ListPartSuppliersAsync(long partId, CancellationToken ct = default);
    Task<List<Domain.MasterData.PartImage>> ListImagesAsync(long partId, CancellationToken ct = default);
    Task ReplaceCodesAsync(long partId, IEnumerable<Domain.MasterData.PartCode> codes, CancellationToken ct = default);
    Task ReplaceFitmentsAsync(long partId, IEnumerable<Domain.MasterData.PartFitment> fitments, CancellationToken ct = default);
    Task ReplaceSuppliersAsync(long partId, IEnumerable<Domain.MasterData.PartSupplier> suppliers, CancellationToken ct = default);

    Task<Domain.MasterData.PartImage?> GetImageAsync(long partId, long imageId, CancellationToken ct = default);
    Task AddImageAsync(Domain.MasterData.PartImage image, CancellationToken ct = default);
    Task RemoveImageAsync(Domain.MasterData.PartImage image, CancellationToken ct = default);
    Task ClearMainImagesAsync(long partId, long? exceptId, CancellationToken ct = default);

    Task<List<SupplierOptionRow>> ListSupplierOptionsAsync(CancellationToken ct = default);
    Task<Domain.MasterData.Supplier?> FindSupplierByNameAsync(string name, CancellationToken ct = default);

    Task<List<string>> ListBrandsAsync(CancellationToken ct = default);
    Task<PagedResult<PartArchiveRow>> QueryAsync(PartArchiveQuery query,
        IReadOnlyList<long>? categoryIds, CancellationToken ct = default);
    Task<List<PartArchiveRow>> QueryForExportAsync(PartArchiveQuery query,
        IReadOnlyList<long>? categoryIds, CancellationToken ct = default);
    Task<PartArchiveDetail?> GetDetailAsync(long id, CancellationToken ct = default);
}
