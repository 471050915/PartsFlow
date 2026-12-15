using System.Globalization;
using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record ReqItemInput(long PartId, decimal Qty, string? Remark = null);

public record ReqInput(string Source, long? WoId, string? Reason, List<ReqItemInput>? Items,
    long OperatorId = 1);

public record RequisitionItemDto(long Id, long PartId, string PartNo, string PartName, string Unit,
    decimal Qty, string? Remark);

public record RequisitionDto(long Id, string ReqNo, long RequesterId, string Source, long? WoId,
    string? Reason, string Status, long? ApprovalId, long? PoId, string? PoNo, DateTime CreatedAt,
    List<RequisitionItemDto> Items, List<PartPriceHistoryRow>? PriceHistory = null);

public record ConvertRequisitionInput(long SupplierId, long OperatorId, long? WarehouseId = null,
    DateOnly? OrderDate = null, DateOnly? ExpectedAt = null);

public record ReceiptLineInput(long PoItemId, decimal Qty, string? BatchNo = null);

public record CreateReceiptInput(long PoId, long? WarehouseId, string? Remark, List<ReceiptLineInput>? Items,
    long OperatorId = 1);

public record ReceiptItemDto(long Id, long PoItemId, long PartId, string PartName, decimal Qty,
    decimal UnitPrice, decimal TaxRate, string? BatchNo);

public record ReceiptDto(long Id, string ReceiptNo, long PoId, string PoNo, long WarehouseId,
    string WarehouseName, long InspectorId, string Status, string? Remark, DateTime CreatedAt,
    List<ReceiptItemDto> Items);

public record InboundSerialInput(long ReceiptItemId, List<string> SerialNos);

public record InboundInput(decimal FreightCost = 0m, decimal OtherCost = 0m, string AllocationMethod = "amount",
    List<InboundSerialInput>? Serials = null, long OperatorId = 1);

public record InboundItemDto(long Id, long ReceiptItemId, long PoItemId, long PartId, string PartName,
    decimal Qty, decimal UnitPriceExTax, decimal TaxRate, decimal AmountExTax, decimal TaxAmount,
    decimal FreightAlloc, decimal OtherAlloc, decimal UnitCost, decimal TotalCost, string? BatchNo);

public record InboundDto(long Id, string InboundNo, long ReceiptId, long PoId, long WarehouseId,
    string WarehouseName, decimal FreightCost, decimal OtherCost, string AllocationMethod, decimal TotalCost,
    DateTime CreatedAt, List<InboundItemDto> Items);

public record InvoiceInput(string InvoiceNo, DateOnly InvoiceDate, decimal AmountExTax, decimal TaxAmount,
    string? Remark = null, long OperatorId = 1);

public record InvoiceDto(long Id, string InvoiceNo, long PoId, long SupplierId, DateOnly InvoiceDate,
    decimal AmountExTax, decimal TaxAmount, decimal TotalAmount, string? Remark, DateTime CreatedAt,
    long? PayableId = null, string? PayableNo = null);

public record PayPayableInput(string PayMethod, decimal Amount, string? Remark = null, long? ApprovalId = null,
    long OperatorId = 1);

public record PayableDto(long Id, string PayableNo, long PoId, long SupplierId, long? InvoiceId,
    string? InvoiceNo, decimal Amount, decimal PaidAmount, string Status, DateTime CreatedAt);

public record PaymentDto(long Id, string PaymentNo, long PayableId, long PoId, decimal Amount,
    string PayMethod, DateTime PaidAt, long OperatorId, string? Remark, DateTime CreatedAt);

public record PurchaseReturnLineInput(long InboundItemId, decimal Qty, string? BatchNo = null,
    List<string>? SerialNos = null);

public record PurchaseReturnInput(long InboundId, string Reason, List<PurchaseReturnLineInput>? Items = null,
    long OperatorId = 1);

public record PurchaseReturnItemDto(long Id, long InboundItemId, long PartId, string PartName, decimal Qty,
    decimal UnitCost, decimal Amount, string? BatchNo);

public record PurchaseReturnDto(long Id, string ReturnNo, long? PoId, long InboundId, long? ReceiptId,
    long SupplierId, long WarehouseId, string? WarehouseName, string Reason, decimal TotalAmount,
    long OperatorId, DateTime CreatedAt, List<PurchaseReturnItemDto> Items);

public partial class HardRulesAppService
{
    private const string MatchToleranceKey = "purchase_match_tolerance_pct";

    public async Task<RequisitionDto> CreateRequisitionAsync(ReqInput input, CancellationToken ct = default)
    {
        if (input.Items is null or { Count: 0 }) throw new DomainException("采购申请至少一条明细");
        var reqNo = await hr.NextNoAsync("purchase_requisition", "req_no", "PR" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var req = PurchaseRequisition.Create(reqNo, input.OperatorId, input.Source ?? "replenish", input.WoId,
            input.Reason);
        foreach (var i in input.Items)
        {
            _ = await partRepo.GetByIdAsync(i.PartId, ct) ?? throw new DomainException($"配件 {i.PartId} 不存在");
            req.AddItem(i.PartId, i.Qty, i.Remark);
        }
        await hr.AddRequisitionAsync(req, ct);
        await uow.SaveChangesAsync(ct);
        return await ToRequisitionDtoAsync(req, ct);
    }

    public async Task<List<RequisitionDto>> ListRequisitionsAsync(CancellationToken ct = default)
    {
        var list = await hr.ListRequisitionsAsync(ct);
        var result = new List<RequisitionDto>();
        foreach (var r in list) result.Add(await ToRequisitionDtoAsync(r, ct));
        return result;
    }

    public async Task<RequisitionDto> GetRequisitionAsync(long id, CancellationToken ct = default)
    {
        var req = await hr.GetRequisitionAsync(id, ct) ?? throw new DomainException($"采购申请 {id} 不存在");
        return await ToRequisitionDtoAsync(req, ct);
    }

    public async Task<RequisitionDto> SubmitRequisitionAsync(long id, string? reason, long operatorId,
        CancellationToken ct = default)
    {
        var req = await hr.GetRequisitionAsync(id, ct) ?? throw new DomainException($"采购申请 {id} 不存在");
        if (req.Status != RequisitionStatus.Draft) throw new DomainException("只有草稿状态的采购申请可提交");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("采购申请原因必填");
        if (await approvalRepo.HasPendingAsync("purchase", req.Id, ct))
            throw new DomainException("该采购申请已有待审批的审批单");

        var partIds = req.Items.Select(i => i.PartId).Distinct().ToList();
        var history = await hr.GetPurchasePriceHistoryAsync(partIds, ct);
        var snapshot = Json(new
        {
            reqId = req.Id, req.ReqNo, req.Source, req.WoId, req.Reason,
            items = req.Items.Select(i => new { i.PartId, i.Qty, i.Remark }).ToList(),
            priceHistory = history.Select(h => new
            {
                h.PartId, h.PartName, h.LastPrice, h.MinPrice, h.MaxPrice, h.OrderCount,
            }).ToList(),
        });
        var log = ApprovalLog.Submit("purchase", req.Id, req.ReqNo,
            $"采购申请 {req.ReqNo} 待店长审批（{req.Items.Count} 项，历史价已附）", reason.Trim(), null,
            new[] { "manager" }, snapshot, operatorId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        req.MarkSubmitted(log.Id);
        await uow.SaveChangesAsync(ct);
        return await ToRequisitionDtoAsync(req, ct);
    }

    public async Task<RequisitionDto> ConvertRequisitionAsync(long id, ConvertRequisitionInput input,
        CancellationToken ct = default)
    {
        var req = await hr.GetRequisitionAsync(id, ct) ?? throw new DomainException($"采购申请 {id} 不存在");
        if (req.Status != RequisitionStatus.Approved)
            throw new DomainException("只有已审批通过的采购申请可转采购订单");
        _ = await masterRepo.GetSupplierAsync(input.SupplierId, ct)
            ?? throw new DomainException($"供应商 {input.SupplierId} 不存在");
        var warehouseId = input.WarehouseId ?? await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未指定入库仓且无默认仓");
        var wh = await hr.GetWarehouseTrackedAsync(warehouseId, ct)
            ?? throw new DomainException($"仓库 {warehouseId} 不存在");
        if (wh.StoreId != store.StoreId) throw new DomainException("只能选择本门店仓库");
        if (wh.WarehouseType != "normal") throw new DomainException("采购入库只能选择正常仓");

        var history = (await hr.GetPurchasePriceHistoryAsync(req.Items.Select(i => i.PartId).Distinct().ToList(), ct))
            .ToDictionary(h => h.PartId);
        var poNo = await poRepo.NextPoNoAsync(ct);
        var po = PurchaseOrder.Create(poNo, input.SupplierId, wh.Id, input.OperatorId,
            input.OrderDate ?? DateOnly.FromDateTime(DateTime.Now), input.ExpectedAt);
        po.Remark = $"采购申请 {req.ReqNo} 转单";
        foreach (var it in req.Items)
        {
            decimal price;
            if (history.TryGetValue(it.PartId, out var h) && h.LastPrice is decimal last) price = last;
            else
            {
                var part = await partRepo.GetByIdAsync(it.PartId, ct);
                price = part?.PurchasePrice ?? 0m;
            }
            po.AddItem(it.PartId, it.Qty, price, 13m);
        }
        await poRepo.AddAsync(po, ct);
        await uow.SaveChangesAsync(ct);
        req.MarkConverted(po.Id);
        await uow.SaveChangesAsync(ct);
        return await ToRequisitionDtoAsync(req, ct);
    }

    public async Task<ReceiptDto> CreateReceiptAsync(CreateReceiptInput input, CancellationToken ct = default)
    {
        var po = await poRepo.GetWithItemsAsync(input.PoId, ct)
            ?? throw new DomainException($"采购单 {input.PoId} 不存在");
        if (po.Status is not (PoStatus.Confirmed or PoStatus.PartialReceived))
            throw new DomainException("只有已确认的采购单可以到货验收");
        if (input.Items is null or { Count: 0 }) throw new DomainException("到货验收单至少一条明细");
        var warehouseId = input.WarehouseId ?? po.WarehouseId;
        var wh = await hr.GetWarehouseTrackedAsync(warehouseId, ct)
            ?? throw new DomainException($"仓库 {warehouseId} 不存在");
        if (wh.StoreId != store.StoreId) throw new DomainException("只能选择本门店仓库");
        if (wh.WarehouseType != "normal") throw new DomainException("采购验收只能选择正常仓");

        var receiptNo = await hr.NextNoAsync("purchase_receipt", "receipt_no",
            "RC" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var receipt = PurchaseReceipt.Create(receiptNo, po.Id, wh.Id, input.OperatorId, input.Remark);
        foreach (var line in input.Items)
        {
            var poItem = po.Items.FirstOrDefault(x => x.Id == line.PoItemId)
                ?? throw new DomainException($"采购明细 {line.PoItemId} 不存在");
            if (line.Qty <= 0) throw new DomainException("到货数量必须大于0");
            var remaining = poItem.Qty - poItem.ReceivedQty;
            if (line.Qty > remaining)
                throw new DomainException($"到货数量超过采购未收数量（订 {poItem.Qty}，已收 {poItem.ReceivedQty}，本次 {line.Qty}）");
            var part = await partRepo.GetByIdAsync(poItem.PartId, ct)
                ?? throw new DomainException($"配件 {poItem.PartId} 不存在");
            var batchNo = string.IsNullOrWhiteSpace(line.BatchNo) ? null : line.BatchNo.Trim();
            if (part.BatchManaged && batchNo is null)
                throw new DomainException($"{part.Name} 为批次管理配件，到货验收必须填写批次号");
            receipt.AddItem(poItem.Id, poItem.PartId, line.Qty, poItem.UnitPrice, poItem.TaxRate, batchNo);
        }
        await hr.AddReceiptAsync(receipt, ct);
        await uow.SaveChangesAsync(ct);
        return await ToReceiptDtoAsync(receipt, po.PoNo, ct);
    }

    public async Task<List<ReceiptDto>> ListReceiptsByPoAsync(long poId, CancellationToken ct = default)
    {
        var po = await poRepo.GetWithItemsAsync(poId, ct);
        var list = await hr.ListReceiptsByPoAsync(poId, ct);
        var result = new List<ReceiptDto>();
        foreach (var r in list) result.Add(await ToReceiptDtoAsync(r, po?.PoNo ?? $"#{poId}", ct));
        return result;
    }

    public async Task<ReceiptDto> GetReceiptAsync(long id, CancellationToken ct = default)
    {
        var receipt = await hr.GetReceiptAsync(id, ct) ?? throw new DomainException($"到货验收单 {id} 不存在");
        var po = await poRepo.GetWithItemsAsync(receipt.PoId, ct);
        return await ToReceiptDtoAsync(receipt, po?.PoNo ?? $"#{receipt.PoId}", ct);
    }

    public async Task<InboundDto> CreateInboundAsync(long receiptId, InboundInput input, CancellationToken ct = default)
    {
        var receipt = await hr.GetReceiptAsync(receiptId, ct)
            ?? throw new DomainException($"到货验收单 {receiptId} 不存在");
        if (receipt.Status == "stocked") throw new DomainException("到货验收单已入库，不能重复入库");
        if (receipt.Items.Count == 0) throw new DomainException("到货验收单没有明细");
        var po = await poRepo.GetWithItemsAsync(receipt.PoId, ct)
            ?? throw new DomainException($"采购单 {receipt.PoId} 不存在");
        var wh = await EnsureWarehouseNotFrozenAsync(receipt.WarehouseId, ct);

        var inboundNo = await hr.NextNoAsync("purchase_inbound", "inbound_no",
            "PI" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var inbound = PurchaseInbound.Create(inboundNo, receipt.Id, po.Id, wh.Id,
            input.FreightCost, input.OtherCost, input.AllocationMethod, input.OperatorId);

        // 1) 先按到货明细验收（更新采购单累计到货），计算入库成本与费用分摊
        var lines = new List<(PurchaseReceiptItem ReceiptItem, PurchaseOrderItem PoItem, Part Part, decimal AmountExTax)>();
        foreach (var ri in receipt.Items.OrderBy(i => i.Id))
        {
            var part = await partRepo.GetByIdAsync(ri.PartId, ct)
                ?? throw new DomainException($"配件 {ri.PartId} 不存在");
            if (part.BatchManaged && string.IsNullOrWhiteSpace(ri.BatchNo))
                throw new DomainException($"{part.Name} 为批次管理配件，入库必须指定批次号");
            var poItem = po.ReceiveLine(ri.PoItemId, ri.Qty);
            if (poItem.PartId != ri.PartId)
                throw new DomainException("到货明细与采购明细配件不一致");
            lines.Add((ri, poItem, part, Math.Round(ri.Qty * ri.UnitPrice, 2)));
        }

        var totalBase = input.AllocationMethod == "amount"
            ? lines.Sum(l => l.AmountExTax)
            : lines.Sum(l => l.ReceiptItem.Qty);
        if (input.AllocationMethod == "weight" && totalBase <= 0) totalBase = lines.Sum(l => l.ReceiptItem.Qty);
        if (totalBase <= 0) totalBase = lines.Count;

        decimal freightLeft = Math.Round(input.FreightCost, 2);
        decimal otherLeft = Math.Round(input.OtherCost, 2);
        for (var idx = 0; idx < lines.Count; idx++)
        {
            var l = lines[idx];
            var isLast = idx == lines.Count - 1;
            var baseValue = input.AllocationMethod == "amount" ? l.AmountExTax : l.ReceiptItem.Qty;
            if (input.AllocationMethod == "weight" && lines.Sum(x => x.ReceiptItem.Qty) <= 0) baseValue = 1m;
            decimal freightAlloc = isLast
                ? freightLeft
                : Math.Round(input.FreightCost * baseValue / totalBase, 2);
            decimal otherAlloc = isLast
                ? otherLeft
                : Math.Round(input.OtherCost * baseValue / totalBase, 2);
            if (isLast && input.FreightCost == 0 && input.OtherCost == 0)
            {
                freightAlloc = 0m;
                otherAlloc = 0m;
            }
            freightLeft -= freightAlloc;
            otherLeft -= otherAlloc;
            var totalCost = Math.Round(l.AmountExTax + freightAlloc + otherAlloc, 4);
            var unitCost = l.ReceiptItem.Qty > 0
                ? Math.Round(totalCost / l.ReceiptItem.Qty, 4, MidpointRounding.AwayFromZero)
                : 0m;
            inbound.AddItem(l.ReceiptItem.Id, l.ReceiptItem.PoItemId, l.ReceiptItem.PartId, l.ReceiptItem.Qty,
                l.ReceiptItem.UnitPrice, l.ReceiptItem.TaxRate, freightAlloc, otherAlloc, unitCost, totalCost,
                l.ReceiptItem.BatchNo);
        }
        inbound.SetTotalCost(Math.Round(inbound.Items.Sum(i => i.TotalCost), 4));

        // 2) 序列号件前置校验，避免入库单已落库但序列号失败
        var serialMap = new Dictionary<long, List<string>>();
        foreach (var s in input.Serials ?? new List<InboundSerialInput>())
            if (!serialMap.ContainsKey(s.ReceiptItemId)) serialMap[s.ReceiptItemId] = s.SerialNos ?? new List<string>();
        foreach (var l in lines.Where(x => x.Part.SerialManaged))
        {
            if (l.ReceiptItem.Qty != Math.Floor(l.ReceiptItem.Qty))
                throw new DomainException($"{l.Part.Name} 为序列号件，入库数量必须为整数");
            if (!serialMap.TryGetValue(l.ReceiptItem.Id, out var sns) || sns.Count != (int)l.ReceiptItem.Qty)
                throw new DomainException($"{l.Part.Name} 需提供 {l.ReceiptItem.Qty} 个序列号");
            if (sns.Distinct().Count() != sns.Count)
                throw new DomainException($"{l.Part.Name} 序列号存在重复");
            foreach (var sn in sns)
                if (await stockRepo.GetSerialAsync(l.ReceiptItem.PartId, sn, ct) is not null)
                    throw new DomainException($"序列号 {sn} 已登记过");
        }

        await hr.AddInboundAsync(inbound, ct);
        await uow.SaveChangesAsync(ct);

        // 3) 入库落库存、批次、序列号与流水
        var serialTxnPairs = new List<(PartSerial Serial, StockTxn Txn)>();
        foreach (var ii in inbound.Items)
        {
            var part = lines.First(l => l.ReceiptItem.Id == ii.ReceiptItemId).Part;
            var batchNo = string.IsNullOrWhiteSpace(ii.BatchNo) ? null : ii.BatchNo.Trim();
            var stock = await GetOrCreateStockAsync(wh.Id, ii.PartId, ct);
            if (part.SerialManaged)
            {
                var sns = serialMap[ii.ReceiptItemId];
                foreach (var sn in sns)
                {
                    var serial = PartSerial.Register(ii.PartId, sn, wh.Id, ii.UnitCost);
                    stock.ApplySerialInbound(ii.UnitCost);
                    await stockRepo.AddSerialAsync(serial, ct);
                    var txn = StockTxn.Create(StockTxnType.PurchaseIn, ii.PartId, wh.Id, 1, ii.UnitCost,
                        input.OperatorId, "purchase_inbound", inbound.Id, ii.Id, sn,
                        $"采购入库 {inbound.InboundNo}", batchNo);
                    await stockRepo.AddTxnAsync(txn, ct);
                    serialTxnPairs.Add((serial, txn));
                }
                if (batchNo is not null) await ReturnBatchAsync(wh.Id, ii.PartId, batchNo, ii.Qty, ii.UnitCost, ct);
            }
            else
            {
                stock.ApplyInbound(ii.Qty, ii.UnitCost);
                if (batchNo is not null) await ReturnBatchAsync(wh.Id, ii.PartId, batchNo, ii.Qty, ii.UnitCost, ct);
                var txn = StockTxn.Create(StockTxnType.PurchaseIn, ii.PartId, wh.Id, ii.Qty, ii.UnitCost,
                    input.OperatorId, "purchase_inbound", inbound.Id, ii.Id, null,
                    $"采购入库 {inbound.InboundNo}", batchNo);
                await stockRepo.AddTxnAsync(txn, ct);
            }
        }
        receipt.Status = "stocked";
        await uow.SaveChangesAsync(ct);
        if (serialTxnPairs.Count > 0)
        {
            foreach (var (serial, txn) in serialTxnPairs) serial.InTxnId = txn.Id;
            await uow.SaveChangesAsync(ct);
        }
        return await ToInboundDtoAsync(inbound, wh.Name, ct);
    }

    public async Task<InboundDto> GetInboundAsync(long id, CancellationToken ct = default)
    {
        var inbound = await hr.GetInboundAsync(id, ct) ?? throw new DomainException($"采购入库单 {id} 不存在");
        var wh = await hr.GetWarehouseTrackedAsync(inbound.WarehouseId, ct);
        return await ToInboundDtoAsync(inbound, wh?.Name ?? $"#{inbound.WarehouseId}", ct);
    }

    public async Task<List<InboundDto>> ListInboundsByPoAsync(long poId, CancellationToken ct = default)
    {
        var list = await hr.ListInboundsByPoAsync(poId, ct);
        var result = new List<InboundDto>();
        foreach (var i in list)
        {
            var wh = await hr.GetWarehouseTrackedAsync(i.WarehouseId, ct);
            result.Add(await ToInboundDtoAsync(i, wh?.Name ?? $"#{i.WarehouseId}", ct));
        }
        return result;
    }

    public async Task<InvoiceDto> CreateInvoiceAsync(long poId, InvoiceInput input, CancellationToken ct = default)
    {
        var po = await poRepo.GetWithItemsAsync(poId, ct) ?? throw new DomainException($"采购单 {poId} 不存在");
        if (string.IsNullOrWhiteSpace(input.InvoiceNo)) throw new DomainException("发票号必填");
        if (input.AmountExTax < 0 || input.TaxAmount < 0) throw new DomainException("发票金额不能为负");
        var invoice = new PurchaseInvoice
        {
            InvoiceNo = input.InvoiceNo.Trim(), PoId = po.Id, SupplierId = po.SupplierId,
            InvoiceDate = input.InvoiceDate, AmountExTax = Math.Round(input.AmountExTax, 2),
            TaxAmount = Math.Round(input.TaxAmount, 2),
            TotalAmount = Math.Round(input.AmountExTax + input.TaxAmount, 2), Remark = input.Remark,
        };
        await hr.AddInvoiceAsync(invoice, ct);
        await uow.SaveChangesAsync(ct);

        var payableNo = await hr.NextNoAsync("purchase_payable", "payable_no",
            "AP" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var payable = PurchasePayable.Create(payableNo, po.Id, po.SupplierId, invoice.Id, invoice.InvoiceNo,
            invoice.TotalAmount);
        await hr.AddPayableAsync(payable, ct);
        await uow.SaveChangesAsync(ct);
        return new InvoiceDto(invoice.Id, invoice.InvoiceNo, invoice.PoId, invoice.SupplierId,
            invoice.InvoiceDate, invoice.AmountExTax, invoice.TaxAmount, invoice.TotalAmount, invoice.Remark,
            invoice.CreatedAt, payable.Id, payable.PayableNo);
    }

    public async Task<List<InvoiceDto>> ListInvoicesByPoAsync(long poId, CancellationToken ct = default)
    {
        var invoices = await hr.ListInvoicesByPoAsync(poId, ct);
        var payables = await hr.ListPayablesAsync(poId, ct);
        return invoices.Select(i =>
        {
            var p = payables.FirstOrDefault(x => x.InvoiceId == i.Id);
            return new InvoiceDto(i.Id, i.InvoiceNo, i.PoId, i.SupplierId, i.InvoiceDate, i.AmountExTax,
                i.TaxAmount, i.TotalAmount, i.Remark, i.CreatedAt, p?.Id, p?.PayableNo);
        }).ToList();
    }

    public async Task<PayableDto> PayPayableAsync(long payableId, PayPayableInput input, CancellationToken ct = default)
    {
        var payable = await hr.GetPayableAsync(payableId, ct)
            ?? throw new DomainException($"采购应付单 {payableId} 不存在");
        var po = await poRepo.GetWithItemsAsync(payable.PoId, ct)
            ?? throw new DomainException($"采购单 {payable.PoId} 不存在");
        if (string.IsNullOrWhiteSpace(input.PayMethod)) throw new DomainException("付款方式必填");

        var (poAmount, inboundAmount, invoiceAmount) = await GetPurchaseThreeAmountsAsync(po, ct);
        var tolPct = await GetToleranceAsync(ct);
        var limit = Math.Round(poAmount * tolPct / 100m, 2);
        var mismatches = new List<string>();
        if (Math.Abs(inboundAmount - poAmount) > limit)
            mismatches.Add($"订单不含税金额 {poAmount} 与入库 {inboundAmount} 偏差超过容差 {tolPct}%");
        if (Math.Abs(invoiceAmount - poAmount) > limit)
            mismatches.Add($"订单不含税金额 {poAmount} 与发票不含税金额 {invoiceAmount} 偏差超过容差 {tolPct}%");
        if (Math.Abs(invoiceAmount - inboundAmount) > limit)
            mismatches.Add($"入库不含税金额 {inboundAmount} 与发票不含税金额 {invoiceAmount} 偏差超过容差 {tolPct}%");
        if (mismatches.Count > 0)
        {
            ApprovalLog? log = null;
            if (input.ApprovalId is long aid)
            {
                log = await approvalRepo.GetAsync(aid, ct) ?? throw new DomainException($"审批单 {aid} 不存在");
                if (log.BizType != "purchase_mismatch" || log.BizId != po.Id)
                    throw new DomainException("审批单与当前采购单不匹配");
                if (log.Status != ApprovalStatus.Approved)
                    throw new DomainException("采购三单差异审批单尚未通过");
                log.MarkConsumed(DateTime.Now);
            }
            else
            {
                log = await approvalRepo.GetConsumableAsync("purchase_mismatch", po.Id, ct);
            }
            if (log is null)
                throw new DomainException(
                    $"采购三单金额不匹配（{string.Join("；", mismatches)}），需店长审批通过后方可付款");
        }

        payable.Pay(Math.Round(input.Amount, 2));
        var paymentNo = await hr.NextNoAsync("purchase_payment", "payment_no",
            "PAY" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var payment = new PurchasePayment
        {
            PaymentNo = paymentNo, PayableId = payable.Id, PoId = payable.PoId, Amount = Math.Round(input.Amount, 2),
            PayMethod = input.PayMethod.Trim(), PaidAt = DateTime.Now, OperatorId = input.OperatorId,
            Remark = input.Remark,
        };
        await hr.AddPaymentAsync(payment, ct);
        await uow.SaveChangesAsync(ct);
        return ToPayableDto(payable);
    }

    public async Task<ApprovalDto> SubmitPurchaseMismatchAsync(long poId, string reason, long requesterId,
        CancellationToken ct = default)
    {
        var po = await poRepo.GetWithItemsAsync(poId, ct) ?? throw new DomainException($"采购单 {poId} 不存在");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("三单差异审批原因必填");
        if (await approvalRepo.HasPendingAsync("purchase_mismatch", po.Id, ct))
            throw new DomainException("该采购单已有待审批的三单差异申请");
        var (poAmount, inboundAmount, invoiceAmount) = await GetPurchaseThreeAmountsAsync(po, ct);
        var snapshot = Json(new { poId, po.PoNo, poAmount, inboundAmount, invoiceAmount });
        var log = ApprovalLog.Submit("purchase_mismatch", po.Id, po.PoNo,
            $"采购单 {po.PoNo} 三单不匹配（订单 {poAmount} / 入库 {inboundAmount} / 发票 {invoiceAmount}）",
            reason.Trim(), null, new[] { "manager" }, snapshot, requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToApprovalDto(log);
    }

    public async Task<List<PayableDto>> ListPayablesAsync(long? poId, CancellationToken ct = default) =>
        (await hr.ListPayablesAsync(poId, ct)).Select(ToPayableDto).ToList();

    public async Task<List<PaymentDto>> ListPaymentsAsync(long? payableId, CancellationToken ct = default) =>
        (await hr.ListPaymentsAsync(payableId, ct)).Select(p => new PaymentDto(p.Id, p.PaymentNo, p.PayableId,
            p.PoId, p.Amount, p.PayMethod, p.PaidAt, p.OperatorId, p.Remark, p.CreatedAt)).ToList();

    public async Task<PurchaseReturnDto> CreatePurchaseReturnAsync(PurchaseReturnInput input,
        CancellationToken ct = default)
    {
        if (input.InboundId <= 0)
            throw new DomainException("采购退货必须关联原入库单（无源退货只能走报损流程）");
        var inbound = await hr.GetInboundAsync(input.InboundId, ct)
            ?? throw new DomainException($"原入库单 {input.InboundId} 不存在（无源退货只能走报损流程）");
        if (input.Items is null or { Count: 0 }) throw new DomainException("采购退货至少一条明细");
        if (string.IsNullOrWhiteSpace(input.Reason)) throw new DomainException("采购退货原因必填");
        var wh = await EnsureWarehouseNotFrozenAsync(inbound.WarehouseId, ct);
        var po = await poRepo.GetWithItemsAsync(inbound.PoId, ct)
            ?? throw new DomainException($"采购单 {inbound.PoId} 不存在");

        var lines = new List<(PurchaseReturnLineInput Line, PurchaseInboundItem InboundItem, Part Part, string? BatchNo)>();
        foreach (var line in input.Items)
        {
            var ii = inbound.Items.FirstOrDefault(i => i.Id == line.InboundItemId)
                ?? throw new DomainException($"入库明细 {line.InboundItemId} 不属于该入库单");
            if (line.Qty <= 0) throw new DomainException("退货数量必须大于0");
            var returned = await hr.GetReturnedQtyAsync(ii.Id, ct);
            if (returned + line.Qty > ii.Qty)
                throw new DomainException($"退货数量超过可退数量（入库 {ii.Qty}，已退 {returned}，本次 {line.Qty}）");
            var batchNo = !string.IsNullOrWhiteSpace(line.BatchNo) ? line.BatchNo.Trim() : ii.BatchNo;
            if (!string.IsNullOrWhiteSpace(ii.BatchNo) && !string.IsNullOrWhiteSpace(batchNo)
                && batchNo != ii.BatchNo)
                throw new DomainException($"退货批次 {batchNo} 与原入库批次 {ii.BatchNo} 不一致");
            var part = await partRepo.GetByIdAsync(ii.PartId, ct)
                ?? throw new DomainException($"配件 {ii.PartId} 不存在");
            lines.Add((line, ii, part, batchNo));
        }

        var returnNo = await hr.NextNoAsync("purchase_return", "return_no",
            "RT" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var ret = PurchaseReturn.Create(returnNo, inbound.PoId, inbound.Id, inbound.ReceiptId, po.SupplierId,
            inbound.WarehouseId, input.Reason, input.OperatorId);
        foreach (var (line, ii, _, batchNo) in lines)
            ret.AddItem(ii.Id, ii.PartId, line.Qty, ii.UnitCost, batchNo);
        await hr.AddPurchaseReturnAsync(ret, ct);
        await uow.SaveChangesAsync(ct);

        foreach (var item in ret.Items)
        {
            var ctx = lines.First(l => l.InboundItem.Id == item.InboundItemId);
            var part = ctx.Part;
            var stock = await stockRepo.GetAsync(wh.Id, part.Id, ct)
                ?? throw new DomainException($"仓库 {wh.Name} 无 {part.Name} 库存记录");
            if (part.SerialManaged)
            {
                if (item.Qty != Math.Floor(item.Qty))
                    throw new DomainException($"{part.Name} 为序列号件，退货数量必须为整数");
                var sns = ctx.Line.SerialNos ?? new List<string>();
                if (sns.Count != (int)item.Qty)
                    throw new DomainException($"{part.Name} 采购退货需提供 {item.Qty} 个序列号");
                foreach (var sn in sns)
                {
                    var serial = await stockRepo.GetSerialAsync(part.Id, sn, ct)
                        ?? throw new DomainException($"序列号 {sn} 未登记");
                    if (serial.Status != SerialStatus.InStock)
                        throw new DomainException($"序列号 {sn} 不在库");
                    serial.MarkScrapped();
                    stock.ApplySerialOutbound(serial.CostPrice);
                    if (item.BatchNo is not null)
                    {
                        var b = await hr.GetBatchAsync(wh.Id, part.Id, item.BatchNo, ct);
                        if (b is not null && b.Qty >= 1) b.Outbound(1);
                    }
                    await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.PurchaseReturn, part.Id, wh.Id,
                        -1, serial.CostPrice, input.OperatorId, "purchase_return", ret.Id, item.Id, sn,
                        $"采购退货 {ret.ReturnNo}（原入库 #{inbound.Id}）", item.BatchNo), ct);
                }
            }
            else
            {
                if (item.BatchNo is not null)
                {
                    var batch = await hr.GetBatchAsync(wh.Id, part.Id, item.BatchNo, ct);
                    if (batch is not null && batch.Qty < item.Qty)
                        throw new DomainException($"批次 {item.BatchNo} 库存不足（余 {batch.Qty}，需退 {item.Qty}）");
                    batch?.Outbound(item.Qty);
                }
                var cost = stock.ApplyOutbound(item.Qty);
                await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.PurchaseReturn, part.Id, wh.Id,
                    -item.Qty, cost, input.OperatorId, "purchase_return", ret.Id, item.Id, null,
                    $"采购退货 {ret.ReturnNo}（原入库 #{inbound.Id}）", item.BatchNo), ct);
            }
        }
        await uow.SaveChangesAsync(ct);
        return await ToPurchaseReturnDtoAsync(ret, wh.Name, ct);
    }

    public async Task<List<PurchaseReturnDto>> ListPurchaseReturnsAsync(CancellationToken ct = default)
    {
        var list = await hr.ListPurchaseReturnsAsync(ct);
        var result = new List<PurchaseReturnDto>();
        foreach (var r in list)
        {
            var wh = await hr.GetWarehouseTrackedAsync(r.WarehouseId, ct);
            result.Add(await ToPurchaseReturnDtoAsync(r, wh?.Name, ct));
        }
        return result;
    }

    public async Task<PurchaseReturnDto> GetPurchaseReturnAsync(long id, CancellationToken ct = default)
    {
        var r = await hr.GetPurchaseReturnAsync(id, ct) ?? throw new DomainException($"采购退货单 {id} 不存在");
        var wh = await hr.GetWarehouseTrackedAsync(r.WarehouseId, ct);
        return await ToPurchaseReturnDtoAsync(r, wh?.Name, ct);
    }

    public async Task<decimal> GetToleranceAsync(CancellationToken ct = default)
    {
        var raw = await hr.GetConfigAsync(MatchToleranceKey, ct);
        return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 1m;
    }

    public async Task<decimal> SetToleranceAsync(decimal pct, CancellationToken ct = default)
    {
        if (pct < 0 || pct > 100) throw new DomainException("三单匹配容差百分比必须在 0-100 之间");
        var value = pct.ToString(CultureInfo.InvariantCulture);
        await hr.SetConfigAsync(MatchToleranceKey, value, "采购三单匹配容差百分比（订单/入库/发票金额偏差超过该值需审批）", ct);
        await AddAuditAsync("sys_config", 0, MatchToleranceKey, "modified",
            $"采购三单匹配容差调整为 {value}%");
        await uow.SaveChangesAsync(ct);
        return pct;
    }

    private async Task<(decimal PoAmount, decimal InboundAmount, decimal InvoiceAmount)> GetPurchaseThreeAmountsAsync(
        PurchaseOrder po, CancellationToken ct)
    {
        var inboundItems = await hr.ListInboundItemsAsync(po.Id, ct);
        var invoices = await hr.ListInvoicesByPoAsync(po.Id, ct);
        return (Math.Round(po.OrderAmount, 2), Math.Round(inboundItems.Sum(i => i.AmountExTax), 2),
            Math.Round(invoices.Sum(i => i.AmountExTax), 2));
    }

    private async Task<RequisitionDto> ToRequisitionDtoAsync(PurchaseRequisition req, CancellationToken ct)
    {
        var items = new List<RequisitionItemDto>();
        foreach (var it in req.Items.OrderBy(i => i.Id))
        {
            var part = await partRepo.GetByIdAsync(it.PartId, ct);
            items.Add(new RequisitionItemDto(it.Id, it.PartId, part?.PartNo ?? $"#{it.PartId}",
                part?.Name ?? $"#{it.PartId}", part?.Unit ?? "", it.Qty, it.Remark));
        }
        string? poNo = null;
        if (req.PoId is long poId)
        {
            var po = await poRepo.GetWithItemsAsync(poId, ct);
            poNo = po?.PoNo;
        }
        return new RequisitionDto(req.Id, req.ReqNo, req.RequesterId, req.Source, req.WoId, req.Reason,
            WorkOrder.Db(req.Status), req.ApprovalId, req.PoId, poNo, req.CreatedAt, items);
    }

    private async Task<ReceiptDto> ToReceiptDtoAsync(PurchaseReceipt receipt, string poNo, CancellationToken ct)
    {
        var wh = await hr.GetWarehouseTrackedAsync(receipt.WarehouseId, ct);
        var items = new List<ReceiptItemDto>();
        foreach (var i in receipt.Items.OrderBy(x => x.Id))
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct);
            items.Add(new ReceiptItemDto(i.Id, i.PoItemId, i.PartId, part?.Name ?? $"#{i.PartId}", i.Qty,
                i.UnitPrice, i.TaxRate, i.BatchNo));
        }
        return new ReceiptDto(receipt.Id, receipt.ReceiptNo, receipt.PoId, poNo, receipt.WarehouseId,
            wh?.Name ?? $"#{receipt.WarehouseId}", receipt.InspectorId, receipt.Status, receipt.Remark,
            receipt.CreatedAt, items);
    }

    private async Task<InboundDto> ToInboundDtoAsync(PurchaseInbound inbound, string warehouseName,
        CancellationToken ct)
    {
        var items = new List<InboundItemDto>();
        foreach (var i in inbound.Items.OrderBy(x => x.Id))
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct);
            items.Add(new InboundItemDto(i.Id, i.ReceiptItemId, i.PoItemId, i.PartId,
                part?.Name ?? $"#{i.PartId}", i.Qty, i.UnitPriceExTax, i.TaxRate, i.AmountExTax, i.TaxAmount,
                i.FreightAlloc, i.OtherAlloc, i.UnitCost, i.TotalCost, i.BatchNo));
        }
        return new InboundDto(inbound.Id, inbound.InboundNo, inbound.ReceiptId, inbound.PoId, inbound.WarehouseId,
            warehouseName, inbound.FreightCost, inbound.OtherCost, inbound.AllocationMethod, inbound.TotalCost,
            inbound.CreatedAt, items);
    }

    private static PayableDto ToPayableDto(PurchasePayable p) => new(p.Id, p.PayableNo, p.PoId, p.SupplierId,
        p.InvoiceId, p.InvoiceNo, p.Amount, p.PaidAmount, WorkOrder.Db(p.Status), p.CreatedAt);

    private async Task<PurchaseReturnDto> ToPurchaseReturnDtoAsync(PurchaseReturn r, string? warehouseName,
        CancellationToken ct)
    {
        var items = new List<PurchaseReturnItemDto>();
        foreach (var i in r.Items.OrderBy(x => x.Id))
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct);
            items.Add(new PurchaseReturnItemDto(i.Id, i.InboundItemId, i.PartId, part?.Name ?? $"#{i.PartId}",
                i.Qty, i.UnitCost, i.Amount, i.BatchNo));
        }
        return new PurchaseReturnDto(r.Id, r.ReturnNo, r.PoId, r.InboundId, r.ReceiptId, r.SupplierId,
            r.WarehouseId, warehouseName, r.Reason, r.TotalAmount, r.OperatorId, r.CreatedAt, items);
    }
}
