using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record IssueInput(long ItemId, decimal Qty, long OperatorId,
    string? SerialNo = null, long? WarehouseId = null, string? BatchNo = null);

public record ReturnInput(long ItemId, decimal Qty, long OperatorId, string? SerialNo = null,
    string? BatchNo = null);

public record StockMoveDto(string TxnType, long PartId, long WarehouseId, decimal QtyChange,
    decimal CostPrice, decimal Amount, string? SerialNo);

public class InventoryAppService(
    IWorkOrderRepository woRepo, IPartRepository partRepo, IStockRepository stockRepo, IUnitOfWork uow,
    HardRulesAppService hard)
{
    public async Task<StockMoveDto> IssueForWorkOrderAsync(long woId, IssueInput input, CancellationToken ct = default)
    {
        var wo = await woRepo.GetWithItemsAsync(woId, ct)
            ?? throw new DomainException($"工单 {woId} 不存在");
        if (wo.Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered
            or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException($"工单状态 {WorkOrder.Db(wo.Status)} 不能领料");
        var item = wo.Items.FirstOrDefault(i => i.Id == input.ItemId)
            ?? throw new DomainException($"工单明细 {input.ItemId} 不存在");
        if (item.ItemType != WorkOrderItemType.Part)
            throw new DomainException("只有配件类明细可以领料出库");
        if (item.Status == WorkOrderItemStatus.Cancelled)
            throw new DomainException("明细已取消，不能领料");
        var partId = item.RefId ?? throw new DomainException("明细未关联配件档案");
        var part = await partRepo.GetByIdAsync(partId, ct)
            ?? throw new DomainException($"配件 {partId} 不存在");

        var warehouseId = input.WarehouseId ?? await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未指定出库仓且无默认仓");
        await hard.EnsureWarehouseNotFrozenAsync(warehouseId, ct);
        var stock = await stockRepo.GetAsync(warehouseId, partId, ct)
            ?? throw new DomainException($"仓库 {warehouseId} 无该配件库存记录");

        StockTxn txn;
        if (part.SerialManaged)
        {
            if (string.IsNullOrWhiteSpace(input.SerialNo))
                throw new DomainException("序列号件出库必须指定序列号");
            var serial = await stockRepo.GetSerialAsync(partId, input.SerialNo, ct)
                ?? throw new DomainException($"序列号 {input.SerialNo} 未登记");
            if (serial.Status != SerialStatus.InStock)
                throw new DomainException($"序列号 {input.SerialNo} 不在库");
            serial.MarkOut(SerialStatus.Installed);
            await hard.ConsumeWorkOrderLocksAsync(woId, warehouseId, partId, 1, ct);
            stock.ApplySerialOutbound(serial.CostPrice);
            txn = StockTxn.Create(StockTxnType.WoIssue, partId, warehouseId, -1, serial.CostPrice,
                input.OperatorId, "work_order", woId, item.Id, input.SerialNo, $"工单领料 {wo.WoNo}");
            await stockRepo.AddTxnAsync(txn, ct);
            await uow.SaveChangesAsync(ct);
            serial.OutTxnId = txn.Id;
            await uow.SaveChangesAsync(ct);
            return new StockMoveDto(WorkOrder.Db(txn.TxnType), partId, warehouseId, txn.QtyChange,
                txn.CostPrice, Math.Abs(txn.QtyChange) * txn.CostPrice, txn.SerialNo);
        }
        else
        {
            if (input.Qty <= 0) throw new DomainException("领料数量必须大于0");
            await hard.ConsumeWorkOrderLocksAsync(woId, warehouseId, partId, input.Qty, ct);
            if (part.BatchManaged)
            {
                var consumed = await hard.ConsumeBatchesAsync(warehouseId, partId, input.Qty, input.BatchNo, ct);
                stock.ApplyOutbound(input.Qty);
                StockTxn? last = null;
                foreach (var c in consumed)
                {
                    last = StockTxn.Create(StockTxnType.WoIssue, partId, warehouseId, -c.Qty, c.CostPrice,
                        input.OperatorId, "work_order", woId, item.Id, null,
                        $"工单领料 {wo.WoNo}（批次 {c.BatchNo}）", c.BatchNo);
                    await stockRepo.AddTxnAsync(last, ct);
                }
                await uow.SaveChangesAsync(ct);
                var avgCost = input.Qty > 0
                    ? Math.Round(consumed.Sum(c => c.Qty * c.CostPrice) / input.Qty, 4)
                    : 0m;
                return new StockMoveDto(WorkOrder.Db(StockTxnType.WoIssue), partId, warehouseId, -input.Qty,
                    avgCost, Math.Round(input.Qty * avgCost, 2), null) ;
            }
            var cost = stock.ApplyOutbound(input.Qty); // 移动加权均价出库
            txn = StockTxn.Create(StockTxnType.WoIssue, partId, warehouseId, -input.Qty, cost,
                input.OperatorId, "work_order", woId, item.Id, null, $"工单领料 {wo.WoNo}");
        }
        await stockRepo.AddTxnAsync(txn, ct);
        await uow.SaveChangesAsync(ct);
        return new StockMoveDto(WorkOrder.Db(txn.TxnType), partId, warehouseId, txn.QtyChange,
            txn.CostPrice, Math.Abs(txn.QtyChange) * txn.CostPrice, txn.SerialNo);
    }

    public async Task<StockMoveDto> ReturnFromWorkOrderAsync(long woId, ReturnInput input, CancellationToken ct = default)
    {
        var wo = await woRepo.GetWithItemsAsync(woId, ct)
            ?? throw new DomainException($"工单 {woId} 不存在");
        var item = wo.Items.FirstOrDefault(i => i.Id == input.ItemId)
            ?? throw new DomainException($"工单明细 {input.ItemId} 不存在");
        var partId = item.RefId ?? throw new DomainException("明细未关联配件档案");

        // 退库按原出库流水的成本价回冲，保证工单成本口径一致
        var issueTxn = await stockRepo.GetLastIssueTxnAsync(item.Id, input.SerialNo, ct)
            ?? throw new DomainException("未找到原出库流水，不能退库");
        var warehouseId = issueTxn.WarehouseId;
        await hard.EnsureWarehouseNotFrozenAsync(warehouseId, ct);
        var part = await partRepo.GetByIdAsync(partId, ct);
        var stock = await stockRepo.GetAsync(warehouseId, partId, ct)
            ?? throw new DomainException($"仓库 {warehouseId} 无该配件库存记录");

        StockTxn txn;
        if (issueTxn.SerialNo is not null)
        {
            var serial = await stockRepo.GetSerialAsync(partId, issueTxn.SerialNo, ct)
                ?? throw new DomainException($"序列号 {issueTxn.SerialNo} 未登记");
            serial.MarkReturn(warehouseId);
            stock.ApplySerialInbound(serial.CostPrice);
            txn = StockTxn.Create(StockTxnType.WoReturn, partId, warehouseId, 1, serial.CostPrice,
                input.OperatorId, "work_order", woId, item.Id, issueTxn.SerialNo, $"工单退库 {wo.WoNo}");
        }
        else
        {
            if (input.Qty <= 0) throw new DomainException("退库数量必须大于0");
            if (input.Qty > Math.Abs(issueTxn.QtyChange))
                throw new DomainException($"退库数量不能超过原出库数量（{Math.Abs(issueTxn.QtyChange)}）");
            stock.ApplyInbound(input.Qty, issueTxn.CostPrice);
            string? batchNo = null;
            if (part?.BatchManaged == true)
            {
                batchNo = !string.IsNullOrWhiteSpace(input.BatchNo)
                    ? input.BatchNo.Trim()
                    : issueTxn.BatchNo ?? $"WR-{wo.WoNo}-{item.Id}";
                await hard.ReturnBatchAsync(warehouseId, partId, batchNo, input.Qty, issueTxn.CostPrice, ct);
            }
            txn = StockTxn.Create(StockTxnType.WoReturn, partId, warehouseId, input.Qty, issueTxn.CostPrice,
                input.OperatorId, "work_order", woId, item.Id, null, $"工单退库 {wo.WoNo}", batchNo);
        }
        await stockRepo.AddTxnAsync(txn, ct);
        await uow.SaveChangesAsync(ct);
        return new StockMoveDto(WorkOrder.Db(txn.TxnType), partId, warehouseId, txn.QtyChange,
            txn.CostPrice, Math.Abs(txn.QtyChange) * txn.CostPrice, txn.SerialNo);
    }

    public async Task<List<StockRow>> GetPartStockAsync(long partId, CancellationToken ct = default) =>
        await stockRepo.GetByPartAsync(partId, ct);
}
