using PartsFlow.Domain.Common;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Domain.Quotations;

public class QuotationItem : BaseEntity
{
    public long QuotationId { get; internal set; }
    public WorkOrderItemType ItemType { get; private set; }
    public long? RefId { get; set; }
    public string ItemName { get; private set; } = null!;
    public string? QualityGrade { get; private set; }
    public decimal Qty { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal? StdHours { get; set; }
    public decimal DiscountRate { get; private set; } = 100m;
    public bool LossAssessFlag { get; set; }

    private QuotationItem() { }

    internal static QuotationItem Create(WorkOrderItemType itemType, long? refId, string itemName,
        decimal qty, decimal unitPrice, string? qualityGrade, decimal? stdHours, decimal discountRate, bool lossAssessFlag)
    {
        if (qty <= 0) throw new DomainException("数量必须大于0");
        if (unitPrice < 0) throw new DomainException("单价不能为负");
        if (discountRate is <= 0 or > 100) throw new DomainException("折扣率必须在(0,100]之间");
        if (itemType == WorkOrderItemType.Labor && unitPrice <= 0)
            throw new DomainException("工时明细必须有工时单价");
        return new QuotationItem
        {
            ItemType = itemType, RefId = refId, ItemName = itemName, Qty = qty, UnitPrice = unitPrice,
            QualityGrade = qualityGrade, StdHours = stdHours, DiscountRate = discountRate,
            LossAssessFlag = lossAssessFlag,
        };
    }

    public decimal LineAmount => Math.Round(Qty * UnitPrice * DiscountRate / 100m, 2);
}
