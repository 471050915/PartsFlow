using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Settlements;

public class SettlementTaxLine : BaseEntity
{
    public long SettlementId { get; set; }
    public string TaxCategory { get; set; } = null!; // service / goods
    public string TaxName { get; set; } = null!;
    public decimal TaxRate { get; set; }
    public decimal AmountExclTax { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
}

public class DailyClose : BaseEntity
{
    public string CloseNo { get; set; } = null!;
    public DateOnly CloseDate { get; set; }
    public string ShiftName { get; set; } = "白班";
    public long CashierId { get; set; }
    public string SummaryJson { get; set; } = "[]";
    public decimal ReceivableTotal { get; set; }
    public decimal CashExpected { get; set; }
    public decimal CashCounted { get; set; }
    public decimal CashDiff { get; set; }
    public string? DiffReason { get; set; }
    public string? SignerName { get; set; }
    public string? SignatureData { get; set; }
    public string Status { get; set; } = "closed";
}

public class SettlementRedflush : BaseEntity
{
    public string RedNo { get; set; } = null!;
    public long SettlementId { get; set; }
    public string Reason { get; set; } = null!;
    public decimal Amount { get; set; }
    public long OperatorId { get; set; }
    public long? ApproverId { get; set; }
    public long? ApprovalId { get; set; }
    public string? SnapshotJson { get; set; }
}
