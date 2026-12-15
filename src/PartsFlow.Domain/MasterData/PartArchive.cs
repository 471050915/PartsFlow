using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MasterData;

public class PartCategory : BaseEntity
{
    public long? ParentId { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public int Level { get; set; } = 1;
    public int Sort { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PartFamily : BaseEntity
{
    public string FamilyNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Alias { get; set; }
    public long? CategoryId { get; set; }
    public string? BaseUnit { get; set; }
    public string? Spec { get; set; }
    public string? Remark { get; set; }
    public bool Status { get; set; } = true;
}

public class PartCode : BaseEntity
{
    public long PartId { get; set; }
    public string Code { get; set; } = null!;
    public string CodeType { get; set; } = "oe";
    public string? Note { get; set; }
}

public class PartFitment : BaseEntity
{
    public long PartId { get; set; }
    public string? Brand { get; set; }
    public string? Series { get; set; }
    public int? YearFrom { get; set; }
    public int? YearTo { get; set; }
    public string? EngineSpec { get; set; }
    public string? Config { get; set; }
    public string? Note { get; set; }
}

public class PartImage : BaseEntity
{
    public long PartId { get; set; }
    public string Url { get; set; } = null!;
    public string? FileName { get; set; }
    public bool IsMain { get; set; }
    public int SortOrder { get; set; }
}

public class PartSupplier : BaseEntity
{
    public long PartId { get; set; }
    public long SupplierId { get; set; }
    public string? SupplierPartNo { get; set; }
    public decimal? SupplyPrice { get; set; }
    public bool TaxIncluded { get; set; } = true;
    public int? LeadDays { get; set; }
    public decimal? Moq { get; set; }
    public bool IsPrimary { get; set; }
    public string? Remark { get; set; }
}
