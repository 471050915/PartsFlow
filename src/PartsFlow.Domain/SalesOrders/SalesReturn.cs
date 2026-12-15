using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.SalesOrders;

public enum SalesReturnStatus { Pending, Approved, Stocked, Refunded }

public class SalesReturn : BaseEntity
{
    public string ReturnNo { get; private set; } = null!;
    public long SoId { get; private set; }
    public string Reason { get; private set; } = null!;
    public SalesReturnStatus Status { get; private set; } = SalesReturnStatus.Pending;
    public long? ApproverId { get; private set; }
    public bool NoSource { get; private set; }
    public string? Remark { get; set; }
    public decimal RefundAmount { get; private set; }
    public long? ApprovalId { get; set; }

    private readonly List<SalesReturnItem> _items = new();
    public IReadOnlyCollection<SalesReturnItem> Items => _items;

    private SalesReturn() { }

    public static SalesReturn Create(string no, long soId, string reason, bool noSource, string? remark, long? approvalId)
    {
        if (reason is not ("quality" or "wrong" or "no_need" or "no_order"))
            throw new DomainException("未知退货原因");
        if (noSource && approvalId is null)
            throw new DomainException("无单退货需审批通过后才能办理");
        return new SalesReturn
        {
            ReturnNo = no, SoId = soId, Reason = reason, NoSource = noSource,
            Remark = remark, ApprovalId = approvalId,
        };
    }

    public SalesReturnItem AddItem(long soItemId, long? partId, decimal qty, decimal refundAmount,
        bool resellable, decimal costPrice, string? serialNos)
    {
        if (qty <= 0) throw new DomainException("退货数量必须大于0");
        if (refundAmount < 0) throw new DomainException("退款金额不能为负");
        var item = new SalesReturnItem
        {
            SoItemId = soItemId, PartId = partId, Qty = qty, RefundAmount = refundAmount,
            Resellable = resellable, CostPrice = costPrice, SerialNos = serialNos,
        };
        _items.Add(item);
        RefundAmount = _items.Sum(i => i.RefundAmount);
        return item;
    }

    public void MarkStocked(long? approverId)
    {
        if (Status is not (SalesReturnStatus.Pending)) throw new DomainException("当前退货单状态不能入库");
        Status = SalesReturnStatus.Stocked;
        if (approverId.HasValue) ApproverId = approverId;
    }

    public void MarkRefunded(long? approverId)
    {
        if (Status is not (SalesReturnStatus.Pending or SalesReturnStatus.Stocked))
            throw new DomainException("当前退货单状态不能退款");
        Status = SalesReturnStatus.Refunded;
        if (approverId.HasValue) ApproverId = approverId;
    }
}

public class SalesReturnItem : BaseEntity
{
    public long ReturnId { get; set; }
    public long SoItemId { get; set; }
    public long? PartId { get; set; }
    public decimal Qty { get; set; }
    public decimal RefundAmount { get; set; }
    public bool Resellable { get; set; } = true;
    public decimal CostPrice { get; set; }
    public string? SerialNos { get; set; }
}
