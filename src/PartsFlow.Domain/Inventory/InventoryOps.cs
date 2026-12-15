using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Inventory;

public class StockBatch : BaseEntity
{
    public long WarehouseId { get; set; }
    public long PartId { get; set; }
    public string BatchNo { get; set; } = null!;
    public decimal Qty { get; set; }
    public decimal CostPrice { get; set; }
    public DateOnly? ProductionDate { get; set; }
    public DateOnly? ExpireDate { get; set; }

    public void Inbound(decimal qty, decimal unitCost)
    {
        if (qty <= 0) throw new DomainException("批次入库数量必须大于0");
        if (unitCost < 0) throw new DomainException("批次成本不能为负");
        var total = Qty * CostPrice + qty * unitCost;
        Qty += qty;
        CostPrice = Qty > 0 ? Math.Round(total / Qty, 4, MidpointRounding.AwayFromZero) : unitCost;
    }

    public void Outbound(decimal qty)
    {
        if (qty <= 0) throw new DomainException("批次出库数量必须大于0");
        if (Qty < qty) throw new DomainException($"批次 {BatchNo} 库存不足（批次余量 {Qty}，需 {qty}）");
        Qty -= qty;
        if (Qty == 0) CostPrice = CostPrice; // keep last cost for traceability
    }
}

public enum TransferNature { Internal, CrossLegal, Franchise }
public enum TransferStatus { Draft, PendingApproval, Approved, Outbound, InTransit, Inbound, Cancelled }

public class StockTransfer : BaseEntity
{
    public string TransferNo { get; private set; } = null!;
    public long FromWarehouseId { get; private set; }
    public long ToWarehouseId { get; private set; }
    public long FromStoreId { get; private set; }
    public long ToStoreId { get; private set; }
    public TransferNature Nature { get; private set; }
    public TransferStatus Status { get; private set; } = TransferStatus.Draft;
    public long ApplicantId { get; private set; }
    public long? ApproverId { get; private set; }
    public long? ApprovalId { get; private set; }
    public DateTime? InTransitAt { get; private set; }
    public DateTime? InboundAt { get; private set; }
    public string? Remark { get; set; }

    private readonly List<StockTransferItem> _items = new();
    public IReadOnlyCollection<StockTransferItem> Items => _items;

    private StockTransfer() { }

    public static StockTransfer Create(string transferNo, long fromWarehouseId, long toWarehouseId,
        long fromStoreId, long toStoreId, TransferNature nature, long applicantId, string? remark)
    {
        if (fromWarehouseId == toWarehouseId) throw new DomainException("调出仓与调入仓不能相同");
        return new StockTransfer
        {
            TransferNo = transferNo, FromWarehouseId = fromWarehouseId, ToWarehouseId = toWarehouseId,
            FromStoreId = fromStoreId, ToStoreId = toStoreId, Nature = nature,
            ApplicantId = applicantId, Remark = remark,
        };
    }

    public StockTransferItem AddItem(long partId, string? batchNo, decimal qty)
    {
        if (Status != TransferStatus.Draft) throw new DomainException("只有草稿状态可以修改调拨明细");
        if (qty <= 0) throw new DomainException("调拨数量必须大于0");
        var item = new StockTransferItem { PartId = partId, BatchNo = batchNo, Qty = qty };
        _items.Add(item);
        return item;
    }

    public void Submit(long? approvalId)
    {
        if (Status != TransferStatus.Draft) throw new DomainException("只有草稿状态可以提交审批");
        if (_items.Count == 0) throw new DomainException("调拨单没有明细，不能提交");
        ApprovalId = approvalId;
        Status = TransferStatus.PendingApproval;
    }

    public void Approve(long approverId)
    {
        if (Status != TransferStatus.PendingApproval) throw new DomainException("当前状态不能审批通过");
        ApproverId = approverId;
        Status = TransferStatus.Approved;
    }

    public void Reject()
    {
        if (Status != TransferStatus.PendingApproval) throw new DomainException("当前状态不能驳回");
        Status = TransferStatus.Cancelled;
    }

    public void MarkOutbound(DateTime now)
    {
        if (Status != TransferStatus.Approved) throw new DomainException("只有审批通过且已出库的调拨单可进入在途");
        Status = TransferStatus.Outbound;
        InTransitAt = now;
        Status = TransferStatus.InTransit;
    }

    public void MarkInbound(DateTime now)
    {
        if (Status != TransferStatus.InTransit) throw new DomainException("只有在途状态的调拨单可以入库");
        InboundAt = now;
        Status = TransferStatus.Inbound;
    }
}

public class StockTransferItem : BaseEntity
{
    public long TransferId { get; set; }
    public long PartId { get; set; }
    public string? BatchNo { get; set; }
    public decimal Qty { get; set; }
    public decimal CostPrice { get; set; }
    public decimal Amount { get; set; }
}

public enum InternalSettleStatus { PendingSign, Signed }

public class InternalSettlement : BaseEntity
{
    public string SettleNo { get; private set; } = null!;
    public long TransferId { get; private set; }
    public long FromStoreId { get; private set; }
    public long ToStoreId { get; private set; }
    public string Period { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public InternalSettleStatus Status { get; private set; } = InternalSettleStatus.PendingSign;
    public long? FromSignedBy { get; private set; }
    public DateTime? FromSignedAt { get; private set; }
    public long? ToSignedBy { get; private set; }
    public DateTime? ToSignedAt { get; private set; }
    public string? Remark { get; set; }

    private InternalSettlement() { }

    public static InternalSettlement Create(string settleNo, long transferId, long fromStoreId,
        long toStoreId, string period, decimal amount, long creatorStoreId)
    {
        if (fromStoreId == toStoreId)
            throw new DomainException("同门店仓间调拨不生成内部结算单");
        if (amount < 0) throw new DomainException("内部结算金额不能为负");
        return new InternalSettlement
        {
            SettleNo = settleNo, TransferId = transferId, FromStoreId = fromStoreId,
            ToStoreId = toStoreId, Period = period, Amount = amount, StoreId = creatorStoreId,
        };
    }

    public void Sign(long signStoreId, long userId, DateTime now)
    {
        if (Status == InternalSettleStatus.Signed) throw new DomainException("内部结算单已双签，不能修改");
        if (signStoreId == FromStoreId)
        {
            if (FromSignedAt is not null) throw new DomainException("调出方已签字");
            FromSignedBy = userId;
            FromSignedAt = now;
        }
        else if (signStoreId == ToStoreId)
        {
            if (ToSignedAt is not null) throw new DomainException("调入方已签字");
            ToSignedBy = userId;
            ToSignedAt = now;
        }
        else throw new DomainException("当前门店不是该内部结算单的调出方或调入方");

        if (FromSignedAt is not null && ToSignedAt is not null) Status = InternalSettleStatus.Signed;
    }
}

public enum StocktakeType { Full, Sample, Cycle }
public enum StocktakeStatus { Counting, PendingApproval, Approved, Cancelled }

public class Stocktake : BaseEntity
{
    public string StocktakeNo { get; private set; } = null!;
    public StocktakeType StocktakeType { get; private set; }
    public long WarehouseId { get; private set; }
    public StocktakeStatus Status { get; private set; } = StocktakeStatus.Counting;
    public bool Frozen { get; private set; } = true;
    public string? Remark { get; set; }
    public long? ApprovalId { get; set; }
    public DateTime? FinishedAt { get; private set; }

    private readonly List<StocktakeItem> _items = new();
    public IReadOnlyCollection<StocktakeItem> Items => _items;

    private Stocktake() { }

    public static Stocktake Create(string no, StocktakeType type, long warehouseId, string? remark)
    {
        return new Stocktake { StocktakeNo = no, StocktakeType = type, WarehouseId = warehouseId, Remark = remark };
    }

    public StocktakeItem AddItem(long partId, string? batchNo, decimal bookQty, decimal costPrice)
    {
        if (Status != StocktakeStatus.Counting) throw new DomainException("只有盘点中状态可以录入");
        var item = new StocktakeItem
        {
            PartId = partId, BatchNo = batchNo, BookQty = bookQty, CostPrice = costPrice,
        };
        _items.Add(item);
        return item;
    }

    public bool HasDiff => _items.Any(i => i.ActualQty is not null && i.DiffQty != 0);

    public void Submit(long? approvalId)
    {
        if (Status != StocktakeStatus.Counting) throw new DomainException("只有盘点中的盘点单可以提交");
        if (_items.Count == 0) throw new DomainException("盘点单没有明细");
        if (_items.Any(i => i.ActualQty is null))
            throw new DomainException("存在未录入实盘数量的明细，不能提交");
        if (_items.Any(i => i.DiffQty != 0 && string.IsNullOrWhiteSpace(i.ReasonCategory)))
            throw new DomainException("存在差异明细未选择差异原因分类，不能提交");
        ApprovalId = approvalId;
        Status = StocktakeStatus.PendingApproval;
    }

    public void Approve(DateTime now)
    {
        if (Status != StocktakeStatus.PendingApproval) throw new DomainException("当前状态不能审批通过");
        Status = StocktakeStatus.Approved;
        Frozen = false;
        FinishedAt = now;
    }

    public void Reject()
    {
        if (Status != StocktakeStatus.PendingApproval) throw new DomainException("当前状态不能驳回");
        Status = StocktakeStatus.Cancelled;
        Frozen = false;
        FinishedAt = DateTime.Now;
    }
}

public class StocktakeItem : BaseEntity
{
    public long StocktakeId { get; set; }
    public long PartId { get; set; }
    public string? BatchNo { get; set; }
    public decimal BookQty { get; set; }
    public decimal? ActualQty { get; set; }
    public decimal DiffQty { get; set; }
    public string? ReasonCategory { get; set; }
    public string? Reason { get; set; }
    public decimal CostPrice { get; set; }

    public void SetActual(decimal actualQty, string? reasonCategory, string? reason)
    {
        if (actualQty < 0) throw new DomainException("实盘数量不能为负");
        ActualQty = actualQty;
        DiffQty = actualQty - BookQty;
        ReasonCategory = reasonCategory;
        Reason = reason;
    }
}
