using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.SalesOrders;

public class SalesOrderItem : BaseEntity
{
    public long SoId { get; internal set; }
    public long PartId { get; private set; }
    public string PartName { get; private set; } = null!;
    public string? OeNo { get; private set; }
    public string? QualityGrade { get; private set; }
    public decimal Qty { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal DiscountRate { get; private set; } = 100m;
    public string? SerialNos { get; set; }
    public decimal ReturnedQty { get; private set; }

    private SalesOrderItem() { }

    internal static SalesOrderItem Create(long partId, string partName, string? oeNo, string? qualityGrade,
        decimal qty, decimal unitPrice, decimal discountRate) => new()
        {
            PartId = partId, PartName = partName, OeNo = oeNo, QualityGrade = qualityGrade,
            Qty = qty, UnitPrice = unitPrice, DiscountRate = discountRate,
        };

    public decimal LineAmount => Math.Round(Qty * UnitPrice * DiscountRate / 100m, 2);

    public void ApplyReturn(decimal qty)
    {
        if (qty <= 0) throw new DomainException("退货数量必须大于0");
        if (ReturnedQty + qty > Qty)
            throw new DomainException($"退货数量超过可退数量（已售 {Qty}，已退 {ReturnedQty}，本次 {qty}）");
        ReturnedQty += qty;
    }
}
