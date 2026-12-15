using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Purchasing;

public enum RequisitionStatus { Draft, Submitted, Approved, Rejected, Converted, Cancelled }
public enum PurchasePayableStatus { Open, Partial, Paid }

public class PurchaseRequisition : BaseEntity
{
    public string ReqNo { get; private set; } = null!;
    public long RequesterId { get; private set; }
    public string Source { get; private set; } = "replenish";
    public long? WoId { get; private set; }
    public string? Reason { get; set; }
    public RequisitionStatus Status { get; private set; } = RequisitionStatus.Draft;
    public long? ApprovalId { get; set; }
    public long? PoId { get; private set; }

    private readonly List<PurchaseRequisitionItem> _items = new();
    public IReadOnlyCollection<PurchaseRequisitionItem> Items => _items;

    private PurchaseRequisition() { }

    public static PurchaseRequisition Create(string reqNo, long requesterId, string source, long? woId, string? reason)
    {
        if (source is not ("replenish" or "wo_shortage" or "central" or "spot"))
            throw new DomainException("未知采购来源");
        return new PurchaseRequisition
        {
            ReqNo = reqNo, RequesterId = requesterId, Source = source, WoId = woId, Reason = reason,
        };
    }

    public PurchaseRequisitionItem AddItem(long partId, decimal qty, string? remark)
    {
        if (Status != RequisitionStatus.Draft) throw new DomainException("只有草稿状态可以修改申请明细");
        if (qty <= 0) throw new DomainException("申请数量必须大于0");
        var item = new PurchaseRequisitionItem { PartId = partId, Qty = qty, Remark = remark };
        _items.Add(item);
        return item;
    }

    public void MarkSubmitted(long? approvalId)
    {
        if (Status != RequisitionStatus.Draft) throw new DomainException("只有草稿状态的采购申请可提交");
        if (_items.Count == 0) throw new DomainException("采购申请没有明细");
        ApprovalId = approvalId;
        Status = RequisitionStatus.Submitted;
    }

    public void Approve()
    {
        if (Status != RequisitionStatus.Submitted) throw new DomainException("当前状态不能审批通过");
        Status = RequisitionStatus.Approved;
    }

    public void Reject()
    {
        if (Status != RequisitionStatus.Submitted) throw new DomainException("当前状态不能驳回");
        Status = RequisitionStatus.Rejected;
    }

    public void MarkConverted(long poId)
    {
        if (Status != RequisitionStatus.Approved) throw new DomainException("只有已审批的采购申请可转订单");
        if (PoId is not null) throw new DomainException("采购申请已转订单");
        PoId = poId;
        Status = RequisitionStatus.Converted;
    }
}

public class PurchaseRequisitionItem : BaseEntity
{
    public long ReqId { get; set; }
    public long PartId { get; set; }
    public decimal Qty { get; set; }
    public string? Remark { get; set; }
}

public class PurchaseReceipt : BaseEntity
{
    public string ReceiptNo { get; private set; } = null!;
    public long PoId { get; private set; }
    public long WarehouseId { get; private set; }
    public long InspectorId { get; private set; }
    public string Status { get; set; } = "inspected";
    public string? Remark { get; set; }

    private readonly List<PurchaseReceiptItem> _items = new();
    public IReadOnlyCollection<PurchaseReceiptItem> Items => _items;

    private PurchaseReceipt() { }

    public static PurchaseReceipt Create(string no, long poId, long warehouseId, long inspectorId, string? remark) =>
        new() { ReceiptNo = no, PoId = poId, WarehouseId = warehouseId, InspectorId = inspectorId, Remark = remark };

    public PurchaseReceiptItem AddItem(long poItemId, long partId, decimal qty, decimal unitPrice,
        decimal taxRate, string? batchNo)
    {
        var item = new PurchaseReceiptItem
        {
            PoItemId = poItemId, PartId = partId, Qty = qty, UnitPrice = unitPrice,
            TaxRate = taxRate, BatchNo = batchNo,
        };
        _items.Add(item);
        return item;
    }
}

public class PurchaseReceiptItem : BaseEntity
{
    public long ReceiptId { get; set; }
    public long PoItemId { get; set; }
    public long PartId { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; } = 13m;
    public string? BatchNo { get; set; }
}

public class PurchaseInbound : BaseEntity
{
    public string InboundNo { get; private set; } = null!;
    public long ReceiptId { get; private set; }
    public long PoId { get; private set; }
    public long WarehouseId { get; private set; }
    public decimal FreightCost { get; private set; }
    public decimal OtherCost { get; private set; }
    public string AllocationMethod { get; private set; } = "amount";
    public decimal TotalCost { get; private set; }
    public long OperatorId { get; private set; }

    private readonly List<PurchaseInboundItem> _items = new();
    public IReadOnlyCollection<PurchaseInboundItem> Items => _items;

    private PurchaseInbound() { }

    public static PurchaseInbound Create(string no, long receiptId, long poId, long warehouseId,
        decimal freight, decimal other, string method, long operatorId)
    {
        if (method is not ("amount" or "qty" or "weight")) throw new DomainException("费用分摊方式仅支持 amount/qty/weight");
        if (freight < 0 || other < 0) throw new DomainException("运费与其他费用不能为负");
        return new PurchaseInbound
        {
            InboundNo = no, ReceiptId = receiptId, PoId = poId, WarehouseId = warehouseId,
            FreightCost = freight, OtherCost = other, AllocationMethod = method, OperatorId = operatorId,
        };
    }

    public void SetTotalCost(decimal total) => TotalCost = total;

    public PurchaseInboundItem AddItem(long receiptItemId, long poItemId, long partId, decimal qty,
        decimal unitPriceExTax, decimal taxRate, decimal freightAlloc, decimal otherAlloc,
        decimal unitCost, decimal totalCost, string? batchNo)
    {
        var amountExTax = Math.Round(qty * unitPriceExTax, 2);
        var item = new PurchaseInboundItem
        {
            ReceiptItemId = receiptItemId, PoItemId = poItemId, PartId = partId, Qty = qty,
            UnitPriceExTax = unitPriceExTax, TaxRate = taxRate,
            TaxAmount = Math.Round(amountExTax * taxRate / 100m, 2), AmountExTax = amountExTax,
            FreightAlloc = freightAlloc, OtherAlloc = otherAlloc, UnitCost = unitCost,
            TotalCost = totalCost, BatchNo = batchNo,
        };
        _items.Add(item);
        return item;
    }
}

public class PurchaseInboundItem : BaseEntity
{
    public long InboundId { get; set; }
    public long ReceiptItemId { get; set; }
    public long PoItemId { get; set; }
    public long PartId { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitPriceExTax { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal AmountExTax { get; set; }
    public decimal FreightAlloc { get; set; }
    public decimal OtherAlloc { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }
    public string? BatchNo { get; set; }
}

public class PurchaseInvoice : BaseEntity
{
    public string InvoiceNo { get; set; } = null!;
    public long PoId { get; set; }
    public long SupplierId { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public decimal AmountExTax { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
}

public class PurchasePayable : BaseEntity
{
    public string PayableNo { get; private set; } = null!;
    public long PoId { get; private set; }
    public long SupplierId { get; private set; }
    public long? InvoiceId { get; set; }
    public string? InvoiceNo { get; set; }
    public decimal Amount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public PurchasePayableStatus Status { get; private set; } = PurchasePayableStatus.Open;

    private PurchasePayable() { }

    public static PurchasePayable Create(string no, long poId, long supplierId, long? invoiceId,
        string? invoiceNo, decimal amount)
    {
        if (amount <= 0) throw new DomainException("应付金额必须大于0");
        return new PurchasePayable
        {
            PayableNo = no, PoId = poId, SupplierId = supplierId, InvoiceId = invoiceId,
            InvoiceNo = invoiceNo, Amount = amount,
        };
    }

    public void Pay(decimal amount)
    {
        if (Status == PurchasePayableStatus.Paid) throw new DomainException("应付单已付清");
        if (amount <= 0) throw new DomainException("付款金额必须大于0");
        if (PaidAmount + amount > Amount)
            throw new DomainException($"付款金额超过应付余额（应付 {Amount}，已付 {PaidAmount}，本次 {amount}）");
        PaidAmount += amount;
        Status = PaidAmount >= Amount ? PurchasePayableStatus.Paid : PurchasePayableStatus.Partial;
    }
}

public class PurchasePayment : BaseEntity
{
    public string PaymentNo { get; set; } = null!;
    public long PayableId { get; set; }
    public long PoId { get; set; }
    public decimal Amount { get; set; }
    public string PayMethod { get; set; } = "bank";
    public DateTime PaidAt { get; set; }
    public long OperatorId { get; set; }
    public string? Remark { get; set; }
}

public class PurchaseReturn : BaseEntity
{
    public string ReturnNo { get; private set; } = null!;
    public long? PoId { get; private set; }
    public long InboundId { get; private set; }
    public long? ReceiptId { get; private set; }
    public long SupplierId { get; private set; }
    public long WarehouseId { get; private set; }
    public string Reason { get; private set; } = null!;
    public decimal TotalAmount { get; private set; }
    public long OperatorId { get; private set; }

    private readonly List<PurchaseReturnItem> _items = new();
    public IReadOnlyCollection<PurchaseReturnItem> Items => _items;

    private PurchaseReturn() { }

    public static PurchaseReturn Create(string no, long? poId, long inboundId, long? receiptId,
        long supplierId, long warehouseId, string reason, long operatorId)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("采购退货原因必填");
        return new PurchaseReturn
        {
            ReturnNo = no, PoId = poId, InboundId = inboundId, ReceiptId = receiptId,
            SupplierId = supplierId, WarehouseId = warehouseId, Reason = reason.Trim(), OperatorId = operatorId,
        };
    }

    public PurchaseReturnItem AddItem(long inboundItemId, long partId, decimal qty, decimal unitCost, string? batchNo)
    {
        if (qty <= 0) throw new DomainException("退货数量必须大于0");
        var item = new PurchaseReturnItem
        {
            InboundItemId = inboundItemId, PartId = partId, Qty = qty, UnitCost = unitCost,
            Amount = Math.Round(qty * unitCost, 2), BatchNo = batchNo,
        };
        _items.Add(item);
        TotalAmount = _items.Sum(i => i.Amount);
        return item;
    }
}

public class PurchaseReturnItem : BaseEntity
{
    public long ReturnId { get; set; }
    public long InboundItemId { get; set; }
    public long PartId { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal Amount { get; set; }
    public string? BatchNo { get; set; }
}
