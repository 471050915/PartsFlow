using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Inventory;

public enum StockTxnType
{
    PurchaseIn, WoIssue, WoReturn, SaleOut, SaleReturnIn,
    AdjustIn, AdjustOut, TransferOut, TransferIn, Scrap, PurchaseReturn
}

public class Stock : BaseEntity
{
    public long WarehouseId { get; private set; }
    public long PartId { get; private set; }
    public decimal Qty { get; private set; }
    public decimal LockedQty { get; private set; }
    public decimal CostAmount { get; private set; }

    public decimal Available => Qty - LockedQty;

    public void Lock(decimal qty)
    {
        if (qty <= 0) throw new DomainException("锁定数量必须大于0");
        if (LockedQty + qty > Qty)
            throw new DomainException($"可用库存不足（现存 {Qty}，已锁 {LockedQty}，需锁 {qty}）");
        LockedQty += qty;
    }

    public void Unlock(decimal qty)
    {
        if (qty <= 0) throw new DomainException("释放数量必须大于0");
        if (qty > LockedQty) throw new DomainException($"释放数量超过锁定量（已锁 {LockedQty}）");
        LockedQty -= qty;
    }

    public void ConsumeLock(decimal qty)
    {
        if (qty <= 0) throw new DomainException("核销锁定数量必须大于0");
        if (qty > LockedQty) throw new DomainException($"核销数量超过锁定量（已锁 {LockedQty}）");
        LockedQty -= qty;
    }

    // 移动加权平均：均价是派生值，不落库；状态量只有数量与成本总值
    public decimal AvgCost => Qty > 0 ? Math.Round(CostAmount / Qty, 4, MidpointRounding.AwayFromZero) : 0m;

    private Stock() { }

    public static Stock Create(long warehouseId, long partId) =>
        new() { WarehouseId = warehouseId, PartId = partId };

    public void ApplyInbound(decimal qty, decimal unitCost)
    {
        if (qty <= 0) throw new DomainException("入库数量必须大于0");
        if (unitCost < 0) throw new DomainException("入库成本不能为负");
        Qty += qty;
        CostAmount = Math.Round(CostAmount + qty * unitCost, 4);
    }

    public decimal ApplyOutbound(decimal qty)
    {
        if (qty <= 0) throw new DomainException("出库数量必须大于0");
        if (Available < qty)
            throw new DomainException($"库存不足（可用{Available}，需{qty}）");
        var cost = AvgCost;
        Qty -= qty;
        CostAmount = Qty == 0 ? 0m : Math.Round(CostAmount - qty * cost, 4);
        return cost;
    }

    // 序列号件出库：成本按单件实际成本，不走加权均价
    public void ApplySerialOutbound(decimal unitCost)
    {
        if (Available < 1) throw new DomainException("库存不足（序列号件需至少1件可用）");
        Qty -= 1;
        CostAmount = Qty == 0 ? 0m : Math.Round(CostAmount - unitCost, 4);
    }

    public void ApplySerialInbound(decimal unitCost)
    {
        Qty += 1;
        CostAmount = Math.Round(CostAmount + unitCost, 4);
    }
}

public class StockTxn : BaseEntity
{
    public StockTxnType TxnType { get; private set; }
    public long PartId { get; private set; }
    public long WarehouseId { get; private set; }
    public long? ToWarehouseId { get; set; }
    public decimal QtyChange { get; private set; }
    public decimal CostPrice { get; private set; }
    public string? BizType { get; set; }
    public long? BizId { get; set; }
    public long? RefItemId { get; set; }
    public string? SerialNo { get; set; }
    public string? BatchNo { get; set; }
    public long OperatorId { get; private set; }
    public string? Remark { get; set; }

    private StockTxn() { }

    public static StockTxn Create(StockTxnType txnType, long partId, long warehouseId,
        decimal qtyChange, decimal costPrice, long operatorId,
        string? bizType = null, long? bizId = null, long? refItemId = null,
        string? serialNo = null, string? remark = null, string? batchNo = null) => new()
    {
        TxnType = txnType, PartId = partId, WarehouseId = warehouseId,
        QtyChange = qtyChange, CostPrice = costPrice, OperatorId = operatorId,
        BizType = bizType, BizId = bizId, RefItemId = refItemId,
        SerialNo = serialNo, Remark = remark, BatchNo = batchNo,
    };
}

public enum SerialStatus { InStock, Sold, Installed, Scrapped }

public class PartSerial : BaseEntity
{
    public long PartId { get; private set; }
    public string SerialNo { get; private set; } = null!;
    public long? WarehouseId { get; set; }
    public SerialStatus Status { get; private set; } = SerialStatus.InStock;
    public decimal CostPrice { get; private set; }
    public long? InTxnId { get; set; }
    public long? OutTxnId { get; set; }

    private PartSerial() { }

    public static PartSerial Register(long partId, string serialNo, long warehouseId, decimal costPrice)
    {
        if (string.IsNullOrWhiteSpace(serialNo)) throw new DomainException("序列号不能为空");
        return new PartSerial
        {
            PartId = partId, SerialNo = serialNo, WarehouseId = warehouseId,
            Status = SerialStatus.InStock, CostPrice = costPrice,
        };
    }

    public void MarkOut(SerialStatus to)
    {
        if (Status != SerialStatus.InStock)
            throw new DomainException($"序列号 {SerialNo} 当前状态不可出库");
        Status = to;
        WarehouseId = null;
    }

    public void MarkScrapped()
    {
        if (Status == SerialStatus.Scrapped)
            throw new DomainException($"序列号 {SerialNo} 已报废");
        Status = SerialStatus.Scrapped;
        WarehouseId = null;
    }

    public void MarkReturn(long warehouseId)
    {
        if (Status == SerialStatus.InStock)
            throw new DomainException($"序列号 {SerialNo} 已在库");
        Status = SerialStatus.InStock;
        WarehouseId = warehouseId;
    }
}
