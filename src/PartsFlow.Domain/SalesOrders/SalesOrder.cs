using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.SalesOrders;

public enum SalesOrderType { Retail, Wholesale }

public enum SalesOrderStatus { Draft, Confirmed, Shipped, Settled, Closed }

public class SalesOrder : BaseEntity
{
    public string SoNo { get; private set; } = null!;
    public SalesOrderType SoType { get; private set; }
    public long CustomerId { get; private set; }
    public long WarehouseId { get; private set; }
    public SalesOrderStatus Status { get; private set; } = SalesOrderStatus.Draft;
    public long? SalesmanId { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? OldPartRecycle { get; set; }
    public long? SettlementId { get; set; }
    public string? Remark { get; set; }

    private readonly List<SalesOrderItem> _items = new();
    public IReadOnlyCollection<SalesOrderItem> Items => _items;

    private SalesOrder() { }

    public static SalesOrder Create(string soNo, SalesOrderType type, long customerId, long warehouseId, long? salesmanId)
    {
        var so = new SalesOrder
        {
            SoNo = soNo, SoType = type, CustomerId = customerId,
            WarehouseId = warehouseId, SalesmanId = salesmanId,
        };
        return so;
    }

    public SalesOrderItem AddItem(long partId, string partName, decimal qty, decimal unitPrice,
        string? oeNo = null, string? qualityGrade = null, decimal discountRate = 100m)
    {
        if (Status is not (SalesOrderStatus.Draft or SalesOrderStatus.Confirmed))
            throw new DomainException("当前状态不能再添加明细");
        if (qty <= 0) throw new DomainException("数量必须大于0");
        if (discountRate is <= 0 or > 100) throw new DomainException("折扣率必须在(0,100]之间");
        var item = SalesOrderItem.Create(partId, partName, oeNo, qualityGrade, qty, unitPrice, discountRate);
        _items.Add(item);
        return item;
    }

    public decimal GrossAmount => _items.Sum(i => i.LineAmount);
    public decimal TotalAmount => GrossAmount - DiscountAmount;

    public void Confirm()
    {
        if (Status != SalesOrderStatus.Draft) throw new DomainException("仅草稿状态的销售单可以确认");
        if (_items.Count == 0) throw new DomainException("无明细不能确认");
        Status = SalesOrderStatus.Confirmed;
    }

    public void Ship()
    {
        if (_items.Count == 0) throw new DomainException("无明细不能出库");
        if (Status != SalesOrderStatus.Confirmed) throw new DomainException("仅已确认的销售单可以出库");
        Status = SalesOrderStatus.Shipped;
    }

    public void MarkSettled(long settlementId)
    {
        SettlementId = settlementId;
        Status = SalesOrderStatus.Settled;
    }

    public void ReopenForResettlement(long settlementId = 0)
    {
        if (Status != SalesOrderStatus.Settled)
            throw new DomainException("只有已结算销售单可红冲重开");
        SettlementId = settlementId > 0 ? settlementId : null;
        Status = SalesOrderStatus.Shipped;
    }
}
