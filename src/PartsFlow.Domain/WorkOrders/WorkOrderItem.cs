using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.WorkOrders;

public class WorkOrderItem : BaseEntity
{
    public long WoId { get; internal set; }
    public WorkOrderItemType ItemType { get; private set; }
    public long? RefId { get; private set; }
    public string ItemName { get; private set; } = null!;
    public string? QualityGrade { get; private set; }
    public decimal Qty { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal? StdHours { get; set; }
    public decimal? ActualHours { get; set; }
    public long? TechId { get; set; }
    public decimal DiscountRate { get; private set; } = 100m;
    public WorkOrderItemSource ItemSource { get; private set; }
    public WorkOrderConfirmStatus ConfirmStatus { get; private set; }
    public string? ConfirmEvidence { get; private set; }
    public bool LossAssessFlag { get; set; }
    public WorkOrderItemStatus Status { get; private set; } = WorkOrderItemStatus.Open;

    public long TempKey { get; private set; }
    private static long _tempSeq = -1;

    private WorkOrderItem() { }

    internal static WorkOrderItem CreateIntakeItem(WorkOrderItemType itemType, long? refId, string itemName,
        decimal qty, decimal unitPrice, string? qualityGrade, decimal discountRate, long? techId)
    {
        Validate(itemType, qty, unitPrice, discountRate);
        return new WorkOrderItem
        {
            ItemType = itemType, RefId = refId, ItemName = itemName, Qty = qty, UnitPrice = unitPrice,
            QualityGrade = qualityGrade, DiscountRate = discountRate, TechId = techId,
            ItemSource = WorkOrderItemSource.Intake,
            ConfirmStatus = WorkOrderConfirmStatus.Confirmed,
            TempKey = _tempSeq--,
        };
    }

    internal static WorkOrderItem CreateAddOnItem(WorkOrderItemType itemType, long? refId, string itemName,
        decimal qty, decimal unitPrice, string? qualityGrade)
    {
        Validate(itemType, qty, unitPrice, 100m);
        return new WorkOrderItem
        {
            ItemType = itemType, RefId = refId, ItemName = itemName, Qty = qty, UnitPrice = unitPrice,
            QualityGrade = qualityGrade, DiscountRate = 100m,
            ItemSource = WorkOrderItemSource.Add,
            ConfirmStatus = WorkOrderConfirmStatus.Pending,
            TempKey = _tempSeq--,
        };
    }

    public decimal LineAmount => Math.Round(Qty * UnitPrice * DiscountRate / 100m, 2);

    public void Confirm(string evidenceJson)
    {
        if (ConfirmStatus != WorkOrderConfirmStatus.Pending)
            throw new DomainException("该明细不是待确认状态");
        if (string.IsNullOrWhiteSpace(evidenceJson))
            throw new DomainException("增项确认必须留存证据（签字/微信确认/照片）");
        ConfirmStatus = WorkOrderConfirmStatus.Confirmed;
        ConfirmEvidence = evidenceJson;
    }

    public void MarkDone() => Status = WorkOrderItemStatus.Done;

    public void Cancel() => Status = WorkOrderItemStatus.Cancelled;

    public void ReportWork(decimal actualHours, long techId)
    {
        if (ItemType != WorkOrderItemType.Labor)
            throw new DomainException("只有工时明细可以报工");
        ActualHours = actualHours;
        TechId = techId;
        Status = WorkOrderItemStatus.Done;
    }

    private static void Validate(WorkOrderItemType itemType, decimal qty, decimal unitPrice, decimal discountRate)
    {
        if (qty <= 0) throw new DomainException("数量必须大于0");
        if (unitPrice < 0) throw new DomainException("单价不能为负");
        if (discountRate is <= 0 or > 100) throw new DomainException("折扣率必须在(0,100]之间");
        if (itemType == WorkOrderItemType.Labor && unitPrice <= 0)
            throw new DomainException("工时明细必须有工时单价");
    }
}
