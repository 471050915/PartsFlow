using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Commissions;

public static class CommissionStatus
{
    public const string Pending = "pending";
    public const string Confirmed = "confirmed";
    public const string Paid = "paid";
    public const string Reversed = "reversed";
}

public static class CommissionType
{
    public const string WoLabor = "wo_labor";
    public const string WoPart = "wo_part";
    public const string WoRevenue = "wo_revenue";
    public const string Sales = "sales";
    public const string CardSale = "card_sale";

    public static readonly string[] All = { WoLabor, WoPart, WoRevenue, Sales, CardSale };
}

public static class CommissionCalcMode
{
    public const string Percent = "percent";
    public const string Fixed = "fixed";
}

public class CommissionRule : BaseEntity
{
    public string RuleName { get; set; } = null!;
    public string CommissionType { get; set; } = null!;
    public string? TargetRole { get; set; }
    public long? TargetUserId { get; set; }
    public string CalcMode { get; set; } = CommissionCalcMode.Percent;
    public decimal Rate { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Remark { get; set; }
}

public class CommissionRecord : BaseEntity
{
    public string SourceType { get; set; } = null!;
    public long SourceId { get; set; }
    public string SourceNo { get; set; } = null!;
    public long SourceItemId { get; set; }
    public long SettlementId { get; set; }
    public string SettlementNo { get; set; } = null!;
    public long UserId { get; set; }
    public string UserName { get; set; } = null!;
    public string? RoleCode { get; set; }
    public string CommissionType { get; set; } = null!;
    public long? RuleId { get; set; }
    public string RuleName { get; set; } = null!;
    public decimal BaseAmount { get; set; }
    public string CalcMode { get; set; } = CommissionCalcMode.Percent;
    public decimal Rate { get; set; }
    public decimal CommissionAmount { get; set; }
    public string Status { get; set; } = CommissionStatus.Pending;
    public DateOnly SettleDate { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public long? ConfirmedBy { get; set; }
    public DateTime? PaidAt { get; set; }
    public long? PaidBy { get; set; }
    public DateTime? ReversedAt { get; set; }
    public long? ReversedBy { get; set; }
    public string? ReverseReason { get; set; }
    public string? Remark { get; set; }

    public void Confirm(DateTime now, long operatorId)
    {
        if (Status != CommissionStatus.Pending)
            throw new DomainException($"提成记录当前状态 {Status}，仅待确认记录可以确认");
        Status = CommissionStatus.Confirmed;
        ConfirmedAt = now;
        ConfirmedBy = operatorId;
    }

    public void MarkPaid(DateTime now, long operatorId)
    {
        if (Status != CommissionStatus.Confirmed)
            throw new DomainException($"提成记录当前状态 {Status}，请先确认后再发放");
        Status = CommissionStatus.Paid;
        PaidAt = now;
        PaidBy = operatorId;
    }

    public bool MarkReversed(DateTime now, long operatorId, string reason)
    {
        if (Status == CommissionStatus.Reversed) return false;
        Status = CommissionStatus.Reversed;
        ReversedAt = now;
        ReversedBy = operatorId;
        ReverseReason = reason;
        return true;
    }
}
