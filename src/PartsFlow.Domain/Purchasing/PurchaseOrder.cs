using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Purchasing;

public enum PoStatus { Draft, Confirmed, PartialReceived, Received, Cancelled }

public class PurchaseOrder : BaseEntity
{
    public string PoNo { get; private set; } = null!;
    public long SupplierId { get; private set; }
    public long WarehouseId { get; private set; }
    public long? BuyerId { get; set; }
    public PoStatus Status { get; private set; } = PoStatus.Draft;
    public DateOnly OrderDate { get; private set; }
    public DateOnly? ExpectedAt { get; set; }
    public string? Remark { get; set; }

    private readonly List<PurchaseOrderItem> _items = new();
    public IReadOnlyCollection<PurchaseOrderItem> Items => _items;

    private PurchaseOrder() { }

    public static PurchaseOrder Create(string poNo, long supplierId, long warehouseId,
        long? buyerId, DateOnly orderDate, DateOnly? expectedAt = null) => new()
    {
        PoNo = poNo, SupplierId = supplierId, WarehouseId = warehouseId,
        BuyerId = buyerId, OrderDate = orderDate, ExpectedAt = expectedAt,
    };

    public PurchaseOrderItem AddItem(long partId, decimal qty, decimal unitPrice, decimal taxRate = 13m)
    {
        if (Status != PoStatus.Draft)
            throw new DomainException("只有草稿状态的采购单可以修改明细");
        if (qty <= 0) throw new DomainException("采购数量必须大于0");
        if (unitPrice < 0) throw new DomainException("采购价不能为负");
        if (taxRate < 0 || taxRate > 100) throw new DomainException("税率必须在 0-100 之间");
        var item = PurchaseOrderItem.Create(partId, qty, unitPrice, taxRate);
        _items.Add(item);
        return item;
    }

    public void Confirm()
    {
        if (Status != PoStatus.Draft)
            throw new DomainException("只有草稿状态的采购单可以确认");
        if (_items.Count == 0)
            throw new DomainException("采购单没有明细，不能确认");
        Status = PoStatus.Confirmed;
    }

    public void Cancel()
    {
        if (Status is PoStatus.Received or PoStatus.Cancelled)
            throw new DomainException("当前状态不能作废");
        Status = PoStatus.Cancelled;
    }

    public decimal OrderAmount => _items.Sum(i => i.Qty * i.UnitPrice);
    public decimal OrderTaxAmount => _items.Sum(i => Math.Round(i.Qty * i.UnitPrice * i.TaxRate / 100m, 2));
    public decimal ReceivedAmount => _items.Sum(i => i.ReceivedQty * i.UnitPrice);

    public PurchaseOrderItem ReceiveLine(long itemId, decimal qty)
    {
        if (Status is not (PoStatus.Confirmed or PoStatus.PartialReceived))
            throw new DomainException("只有已确认的采购单可以收货");
        var item = _items.FirstOrDefault(i => i.Id == itemId || i.TempKey == itemId)
            ?? throw new DomainException("采购明细不存在");
        item.Receive(qty);
        Status = _items.All(i => i.ReceivedQty >= i.Qty) ? PoStatus.Received : PoStatus.PartialReceived;
        return item;
    }
}

public class PurchaseOrderItem
{
    public long Id { get; private set; }
    public long PoId { get; internal set; }
    public long PartId { get; private set; }
    public decimal Qty { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal ReceivedQty { get; private set; }
    public decimal TaxRate { get; private set; } = 13m;

    public long TempKey { get; private set; }
    private static long _tempSeq = -1;

    internal PurchaseOrderItem()
    {
        TempKey = _tempSeq--;
    }

    internal static PurchaseOrderItem Create(long partId, decimal qty, decimal unitPrice, decimal taxRate = 13m) => new()
    {
        PartId = partId, Qty = qty, UnitPrice = unitPrice, TaxRate = taxRate,
    };

    internal void Receive(decimal qty)
    {
        if (qty <= 0) throw new DomainException("收货数量必须大于0");
        if (ReceivedQty + qty > Qty)
            throw new DomainException($"收货数量超出采购数量（订{Qty}，已收{ReceivedQty}，本次{qty}）");
        ReceivedQty += qty;
    }
}
