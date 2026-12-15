using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MasterData;

public class Part : BaseEntity
{
    public long? FamilyId { get; set; }
    public PartFamily? Family { get; set; }
    public string PartNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Alias { get; set; }
    public string? PinyinCode { get; set; }
    public string? Brand { get; set; }
    public string QualityGrade { get; set; } = "brand";
    public string? Spec { get; set; }
    public string? Origin { get; set; }
    public string Unit { get; set; } = "个";
    public string? PurchaseUnit { get; set; }
    public decimal ConversionRate { get; set; } = 1m;
    public string? MinSaleUnit { get; set; }
    public string? Barcode { get; set; }
    public long? CategoryId { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? RetailPrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? MemberPrice { get; set; }
    public int StockLower { get; set; }
    public int StockUpper { get; set; }
    public bool SerialManaged { get; set; }
    public bool BatchManaged { get; set; }
    public int? ShelfLifeMonths { get; set; }
    public int? WarrantyMonth { get; set; }
    public int? WarrantyKm { get; set; }
    public bool FitmentUniversal { get; set; }
    public string? Remark { get; set; }
    public bool IsActive { get; set; } = true;

    public List<PartCode> Codes { get; set; } = [];
    public List<PartFitment> Fitments { get; set; } = [];
    public List<PartSupplier> PartSuppliers { get; set; } = [];
    public List<PartImage> Images { get; set; } = [];
}

public class PartPricePolicy : BaseEntity
{
    public long PartId { get; set; }
    public decimal? RetailPrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? MemberPrice { get; set; }
    public decimal? MinSalePrice { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }
}

public class Supplier : BaseEntity
{
    public string SupplierNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? CreditCode { get; set; }
    public string? Contact { get; set; }
    public string? Phone { get; set; }
    public string? Addr { get; set; }
    public string SettleType { get; set; } = "cash";
    public int CreditPeriodDays { get; set; }
    public string? Remark { get; set; }
}

public class Warehouse : BaseEntity
{
    public string WarehouseCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Addr { get; set; }
    public bool IsDefault { get; set; }
    public bool Status { get; set; } = true;
    public string WarehouseType { get; set; } = "normal";
    public bool StocktakeFrozen { get; set; }
}
