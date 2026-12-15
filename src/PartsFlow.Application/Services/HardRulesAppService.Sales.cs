using System.Text.Json;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record SalesReturnLineInput(long SoItemId, decimal Qty, bool Resellable = true,
    List<string>? SerialNos = null, string? BatchNo = null);

public record SalesReturnInput(long SoId, string Reason, string? Remark, List<SalesReturnLineInput>? Items,
    long OperatorId = 1);

public record SalesReturnItemDto(long Id, long SoItemId, long? PartId, string? PartName, decimal Qty,
    decimal RefundAmount, bool Resellable, decimal CostPrice, string? SerialNos);

public record SalesReturnDto(long Id, string ReturnNo, long SoId, string? SoNo, string Reason, string Status,
    long? ApproverId, bool NoSource, string? Remark, decimal RefundAmount, long? ApprovalId,
    DateTime CreatedAt, List<SalesReturnItemDto> Items);

public record NoSourceReturnLineInput(long PartId, decimal Qty, decimal UnitPrice, bool Resellable = true,
    string? BatchNo = null, List<string>? SerialNos = null);

public record NoSourceReturnRequestInput(string Reason, string? Remark, List<NoSourceReturnLineInput>? Items,
    long? WarehouseId = null, long OperatorId = 1);

public partial class HardRulesAppService
{
    public async Task<SalesReturnDto> CreateSalesReturnAsync(SalesReturnInput input,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Reason))
            throw new DomainException("退货原因必填");
        if (input.Reason == "no_order")
            throw new DomainException("无单退货请走无单退货审批流程");
        if (input.Items is null or { Count: 0 }) throw new DomainException("退货单至少一条明细");
        var so = await soRepo.GetWithItemsAsync(input.SoId, ct)
            ?? throw new DomainException($"销售单 {input.SoId} 不存在");
        if (so.Status is not (SalesOrderStatus.Shipped or SalesOrderStatus.Settled))
            throw new DomainException($"销售单状态 {WorkOrder.Db(so.Status)} 不能退货（需已出库/已结算）");
        var wh = await EnsureWarehouseNotFrozenAsync(so.WarehouseId, ct);

        var plans = new List<(SalesReturnLineInput Line, SalesOrderItem SoItem, Part Part, decimal Refund,
            decimal Cost, List<string>? Serials)>();
        foreach (var line in input.Items)
        {
            var soItem = so.Items.FirstOrDefault(i => i.Id == line.SoItemId)
                ?? throw new DomainException($"明细 {line.SoItemId} 不属于该销售单");
            if (line.Qty <= 0) throw new DomainException("退货数量必须大于0");
            soItem.ApplyReturn(line.Qty);
            var part = await partRepo.GetByIdAsync(soItem.PartId, ct)
                ?? throw new DomainException($"配件 {soItem.PartId} 不存在");
            var refund = Math.Round(soItem.LineAmount / soItem.Qty * line.Qty, 2);

            decimal cost;
            List<string>? serials = null;
            if (part.SerialManaged)
            {
                if (line.Qty != Math.Floor(line.Qty))
                    throw new DomainException($"{part.Name} 为序列号件，退货数量必须为整数");
                serials = line.SerialNos ?? new List<string>();
                if (serials.Count != (int)line.Qty)
                    throw new DomainException($"{part.Name} 退货需提供 {line.Qty} 个序列号");
                var costs = new List<decimal>();
                foreach (var sn in serials)
                {
                    var serial = await stockRepo.GetSerialAsync(part.Id, sn, ct)
                        ?? throw new DomainException($"序列号 {sn} 未登记");
                    if (serial.Status is not (SerialStatus.Sold or SerialStatus.Installed))
                        throw new DomainException($"序列号 {sn} 当前状态不可退货（{WorkOrder.Db(serial.Status)}）");
                    costs.Add(serial.CostPrice);
                }
                cost = costs.Count > 0 ? Math.Round(costs.Average(), 4) : 0m;
            }
            else
            {
                var outTxn = await hr.GetLastSaleOutTxnAsync(soItem.Id, soItem.PartId, ct);
                if (outTxn is not null) cost = outTxn.CostPrice;
                else
                {
                    var stock = await stockRepo.GetAsync(wh.Id, part.Id, ct);
                    cost = stock is not null && stock.Qty > 0 ? stock.AvgCost : part.PurchasePrice ?? 0m;
                }
            }
            plans.Add((line, soItem, part, refund, cost, serials));
        }

        var returnNo = await hr.NextNoAsync("sales_return", "return_no",
            "SR" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var ret = SalesReturn.Create(returnNo, so.Id, input.Reason, false, input.Remark, null);
        var created = new List<(Part Part, SalesReturnItem Item, string? BatchNo, List<string>? Serials)>();
        foreach (var p in plans)
        {
            var item = ret.AddItem(p.SoItem.Id, p.Part.Id, p.Line.Qty, p.Refund, p.Line.Resellable, p.Cost,
                p.Serials is null ? null : JsonSerializer.Serialize(p.Serials));
            created.Add((p.Part, item, p.Line.BatchNo, p.Serials));
        }
        await hr.AddSalesReturnAsync(ret, ct);
        await uow.SaveChangesAsync(ct);

        await ProcessSalesReturnStockAsync(ret, wh, created, input.OperatorId, ct);

        ret.MarkStocked(input.OperatorId);
        await uow.SaveChangesAsync(ct);
        return await ToSalesReturnDtoAsync(ret, ct);
    }

    public async Task<ApprovalDto> RequestNoSourceReturnAsync(NoSourceReturnRequestInput input,
        long requesterId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Reason)) throw new DomainException("无单退货原因必填");
        if (input.Items is null or { Count: 0 }) throw new DomainException("无单退货至少一条明细");
        var lines = new List<object>();
        decimal amount = 0m;
        foreach (var i in input.Items)
        {
            if (i.Qty <= 0) throw new DomainException("退货数量必须大于0");
            if (i.UnitPrice < 0) throw new DomainException("退货单价不能为负");
            var part = await partRepo.GetByIdAsync(i.PartId, ct)
                ?? throw new DomainException($"配件 {i.PartId} 不存在");
            var lineAmt = Math.Round(i.Qty * i.UnitPrice, 2);
            amount += lineAmt;
            lines.Add(new
            {
                partId = part.Id, partNo = part.PartNo, partName = part.Name, qty = i.Qty,
                unitPrice = i.UnitPrice, amount = lineAmt, resellable = i.Resellable,
                batchNo = i.BatchNo, serialNos = i.SerialNos,
            });
        }
        if (await approvalRepo.HasPendingAsync("refund", 0, ct))
            throw new DomainException("已有待审批的无单退货申请");
        var snapshot = Json(new
        {
            noSource = true, reason = input.Reason, remark = input.Remark,
            warehouseId = input.WarehouseId, items = lines,
        });
        var log = ApprovalLog.Submit("refund", 0, null,
            $"无单退货申请：{input.Items.Count} 项，应退金额 {amount} 元",
            input.Reason.Trim(), amount, new[] { "manager" }, snapshot, requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToApprovalDto(log);
    }

    public async Task<SalesReturnDto> CreateNoSourceReturnAsync(NoSourceReturnRequestInput input,
        long approvalId, long operatorId, CancellationToken ct = default)
    {
        var log = await approvalRepo.GetAsync(approvalId, ct)
            ?? throw new DomainException($"审批单 {approvalId} 不存在");
        if (log.BizType != "refund") throw new DomainException("审批单不是无单退货类型");
        if (log.Status != ApprovalStatus.Approved)
            throw new DomainException("无单退货审批单尚未通过");
        if (log.ConsumedAt is not null) throw new DomainException("无单退货审批单已被使用");

        var warehouseId = input.WarehouseId ?? await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未指定仓库且无默认仓");
        var wh = await EnsureWarehouseNotFrozenAsync(warehouseId, ct);

        var items = input.Items ?? new List<NoSourceReturnLineInput>();
        if (items.Count == 0)
        {
            using var doc = JsonDocument.Parse(log.SnapshotJson ?? "{}");
            if (doc.RootElement.TryGetProperty("items", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in arr.EnumerateArray())
                {
                    var partId = el.GetProperty("partId").GetInt64();
                    var qty = el.GetProperty("qty").GetDecimal();
                    var price = el.GetProperty("unitPrice").GetDecimal();
                    var resellable = !el.TryGetProperty("resellable", out var r) || r.ValueKind != JsonValueKind.False;
                    string? batchNo = el.TryGetProperty("batchNo", out var b) && b.ValueKind == JsonValueKind.String
                        ? b.GetString() : null;
                    List<string>? sns = null;
                    if (el.TryGetProperty("serialNos", out var s) && s.ValueKind == JsonValueKind.Array)
                        sns = s.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x != "").ToList();
                    items.Add(new NoSourceReturnLineInput(partId, qty, price, resellable, batchNo, sns));
                }
            }
        }
        if (items.Count == 0) throw new DomainException("无单退货明细不能为空");

        var plans = new List<(NoSourceReturnLineInput Line, Part Part, decimal Cost, List<string>? Serials)>();
        foreach (var i in items)
        {
            if (i.Qty <= 0) throw new DomainException("退货数量必须大于0");
            if (i.UnitPrice < 0) throw new DomainException("退货单价不能为负");
            var part = await partRepo.GetByIdAsync(i.PartId, ct)
                ?? throw new DomainException($"配件 {i.PartId} 不存在");
            List<string>? serials = null;
            decimal cost = part.PurchasePrice ?? 0m;
            if (part.SerialManaged)
            {
                if (i.Qty != Math.Floor(i.Qty))
                    throw new DomainException($"{part.Name} 为序列号件，退货数量必须为整数");
                serials = i.SerialNos ?? new List<string>();
                if (serials.Count != (int)i.Qty)
                    throw new DomainException($"{part.Name} 退货需提供 {i.Qty} 个序列号");
                var costs = new List<decimal>();
                foreach (var sn in serials)
                {
                    var serial = await stockRepo.GetSerialAsync(part.Id, sn, ct)
                        ?? throw new DomainException($"序列号 {sn} 未登记");
                    if (serial.Status is not (SerialStatus.Sold or SerialStatus.Installed))
                        throw new DomainException($"序列号 {sn} 当前状态不可退货（{WorkOrder.Db(serial.Status)}）");
                    costs.Add(serial.CostPrice);
                }
                if (costs.Count > 0) cost = Math.Round(costs.Average(), 4);
            }
            else
            {
                var stock = await stockRepo.GetAsync(wh.Id, part.Id, ct);
                if (stock is not null && stock.Qty > 0) cost = stock.AvgCost;
            }
            plans.Add((i, part, cost, serials));
        }

        var returnNo = await hr.NextNoAsync("sales_return", "return_no",
            "SR" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var ret = SalesReturn.Create(returnNo, 0, "no_order", true, input.Remark ?? log.Reason, log.Id);
        var created = new List<(Part Part, SalesReturnItem Item, string? BatchNo, List<string>? Serials)>();
        foreach (var p in plans)
        {
            var refund = Math.Round(p.Line.Qty * p.Line.UnitPrice, 2);
            var item = ret.AddItem(0, p.Part.Id, p.Line.Qty, refund, p.Line.Resellable, p.Cost,
                p.Serials is null ? null : JsonSerializer.Serialize(p.Serials));
            created.Add((p.Part, item, p.Line.BatchNo, p.Serials));
        }
        await hr.AddSalesReturnAsync(ret, ct);
        await uow.SaveChangesAsync(ct);

        await ProcessSalesReturnStockAsync(ret, wh, created, operatorId, ct);

        log.MarkConsumed(DateTime.Now);
        ret.MarkStocked(operatorId);
        await uow.SaveChangesAsync(ct);
        return await ToSalesReturnDtoAsync(ret, ct);
    }

    public async Task<SalesReturnDto> RefundSalesReturnAsync(long id, long operatorId,
        CancellationToken ct = default)
    {
        var ret = await hr.GetSalesReturnAsync(id, ct) ?? throw new DomainException($"退货单 {id} 不存在");
        ret.MarkRefunded(operatorId);
        await uow.SaveChangesAsync(ct);
        return await ToSalesReturnDtoAsync(ret, ct);
    }

    public async Task<List<SalesReturnDto>> ListSalesReturnsAsync(CancellationToken ct = default)
    {
        var list = await hr.ListSalesReturnsAsync(ct);
        var result = new List<SalesReturnDto>();
        foreach (var r in list) result.Add(await ToSalesReturnDtoAsync(r, ct));
        return result;
    }

    public async Task<SalesReturnDto> GetSalesReturnAsync(long id, CancellationToken ct = default)
    {
        var r = await hr.GetSalesReturnAsync(id, ct) ?? throw new DomainException($"退货单 {id} 不存在");
        return await ToSalesReturnDtoAsync(r, ct);
    }

    private async Task ProcessSalesReturnStockAsync(SalesReturn ret, Warehouse wh,
        List<(Part Part, SalesReturnItem Item, string? BatchNo, List<string>? Serials)> lines,
        long operatorId, CancellationToken ct)
    {
        foreach (var (part, item, lineBatchNo, serials) in lines)
        {
            if (part.SerialManaged)
            {
                foreach (var sn in serials ?? new List<string>())
                {
                    var serial = await stockRepo.GetSerialAsync(part.Id, sn, ct)
                        ?? throw new DomainException($"序列号 {sn} 未登记");
                    if (!item.Resellable)
                    {
                        serial.MarkScrapped();
                        await AddAuditAsync("sales_return", ret.Id, ret.ReturnNo, "scrap_serial",
                            $"退货序列号 {sn} 不可再销售，直接报废不入库");
                        continue;
                    }
                    serial.MarkReturn(wh.Id);
                    var stock = await GetOrCreateStockAsync(wh.Id, part.Id, ct);
                    stock.ApplySerialInbound(serial.CostPrice);
                    await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.SaleReturnIn, part.Id, wh.Id,
                        1, serial.CostPrice, operatorId, "sales_return", ret.Id, item.Id, sn,
                        $"销售退货入库 {ret.ReturnNo}"), ct);
                }
            }
            else if (item.Resellable)
            {
                var stock = await GetOrCreateStockAsync(wh.Id, part.Id, ct);
                stock.ApplyInbound(item.Qty, item.CostPrice);
                string? batchNo = null;
                if (part.BatchManaged)
                {
                    batchNo = string.IsNullOrWhiteSpace(lineBatchNo) ? "SR-" + ret.ReturnNo : lineBatchNo.Trim();
                    await ReturnBatchAsync(wh.Id, part.Id, batchNo, item.Qty, item.CostPrice, ct);
                }
                await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.SaleReturnIn, part.Id, wh.Id,
                    item.Qty, item.CostPrice, operatorId, "sales_return", ret.Id, item.Id, null,
                    $"销售退货入库 {ret.ReturnNo}", batchNo), ct);
            }
            else
            {
                await AddAuditAsync("sales_return", ret.Id, ret.ReturnNo, "scrap_item",
                    $"退货配件 {part.Name} ×{item.Qty} 不可再销售，不入库");
            }
        }
    }

    private async Task<SalesReturnDto> ToSalesReturnDtoAsync(SalesReturn r, CancellationToken ct)
    {
        string? soNo = null;
        if (r.SoId > 0)
        {
            var so = await soRepo.GetWithItemsAsync(r.SoId, ct);
            soNo = so?.SoNo;
        }
        var items = new List<SalesReturnItemDto>();
        foreach (var i in r.Items.OrderBy(x => x.Id))
        {
            string? partName = null;
            if (i.PartId is long pid)
            {
                var part = await partRepo.GetByIdAsync(pid, ct);
                partName = part?.Name;
            }
            items.Add(new SalesReturnItemDto(i.Id, i.SoItemId, i.PartId, partName, i.Qty, i.RefundAmount,
                i.Resellable, i.CostPrice, i.SerialNos));
        }
        return new SalesReturnDto(r.Id, r.ReturnNo, r.SoId, soNo, r.Reason, WorkOrder.Db(r.Status),
            r.ApproverId, r.NoSource, r.Remark, r.RefundAmount, r.ApprovalId, r.CreatedAt, items);
    }
}
