using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record BatchDto(long Id, long WarehouseId, string WarehouseName, long PartId, string PartNo,
    string PartName, string BatchNo, decimal Qty, decimal CostPrice, DateOnly? ProductionDate, DateOnly? ExpireDate);

public record TransferItemInput(long PartId, decimal Qty, string? BatchNo = null);

public record CreateTransferInput(long FromWarehouseId, long ToWarehouseId, string Nature, string? Remark,
    List<TransferItemInput>? Items = null, long OperatorId = 1);

public record StockTransferItemDto(long Id, long PartId, string PartNo, string PartName, string? BatchNo,
    decimal Qty, decimal CostPrice, decimal Amount);

public record StockTransferDto(long Id, string TransferNo, long FromWarehouseId, string? FromWarehouseName,
    long ToWarehouseId, string? ToWarehouseName, long FromStoreId, long ToStoreId, string Nature, string Status,
    long ApplicantId, long? ApproverId, long? ApprovalId, DateTime? InTransitAt, DateTime? InboundAt,
    string? Remark, DateTime CreatedAt, List<StockTransferItemDto> Items);

public record InternalSettlementDto(long Id, string SettleNo, long TransferId, long FromStoreId, long ToStoreId,
    string Period, decimal Amount, string Status, long? FromSignedBy, DateTime? FromSignedAt, long? ToSignedBy,
    DateTime? ToSignedAt, string? Remark, DateTime CreatedAt);

public record StocktakeInput(string Type, long WarehouseId, string? Remark, List<long>? PartIds = null,
    long OperatorId = 1);

public record StocktakeItemUpdateInput(decimal ActualQty, string? ReasonCategory, string? Reason);

public record StocktakeItemDto(long Id, long PartId, string PartNo, string PartName, string? BatchNo,
    decimal BookQty, decimal? ActualQty, decimal DiffQty, string? ReasonCategory, string? Reason,
    decimal CostPrice);

public record StocktakeDto(long Id, string StocktakeNo, string StocktakeType, long WarehouseId,
    string WarehouseName, string Status, bool Frozen, string? Remark, long? ApprovalId, DateTime? FinishedAt,
    DateTime CreatedAt, List<StocktakeItemDto> Items);

public record BatchConsumeLine(string BatchNo, decimal Qty, decimal CostPrice);

public partial class HardRulesAppService
{
    private static readonly string[] StocktakeReasonCategories = { "loss", "leak", "damage", "error", "other" };

    public async Task<List<WarehouseStoreOption>> ListTransferWarehouseOptionsAsync(
        CancellationToken ct = default) => await hr.ListAllNormalWarehousesAsync(ct);

    public async Task<Warehouse> EnsureWarehouseNotFrozenAsync(long warehouseId, CancellationToken ct = default)
    {
        var wh = await hr.GetWarehouseTrackedAsync(warehouseId, ct)
            ?? throw new DomainException($"仓库 {warehouseId} 不存在");
        if (wh.StoreId != store.StoreId)
            throw new DomainException("只能操作本门店仓库");
        if (wh.WarehouseType != "normal")
            throw new DomainException($"仓库 {wh.Name} 为在途虚拟仓，不能直接出入库");
        if (wh.StocktakeFrozen)
            throw new DomainException($"仓库 {wh.Name} 盘点冻结中，不能出入库");
        return wh;
    }

    public async Task<Stock> GetOrCreateStockAsync(long warehouseId, long partId, CancellationToken ct = default)
    {
        var stock = await stockRepo.GetAsync(warehouseId, partId, ct);
        if (stock is not null) return stock;
        stock = Stock.Create(warehouseId, partId);
        await stockRepo.AddAsync(stock, ct);
        return stock;
    }

    private async Task<Stock> GetOrCreateStockAnyStoreAsync(long warehouseId, long partId,
        CancellationToken ct = default)
    {
        var stock = await hr.GetStockAnyStoreTrackedAsync(warehouseId, partId, ct);
        if (stock is not null) return stock;
        stock = Stock.Create(warehouseId, partId);
        await stockRepo.AddAsync(stock, ct);
        return stock;
    }

    /// 批次出库：指定批次按指定批次扣减，未指定按 FIFO（效期优先）
    public async Task<List<BatchConsumeLine>> ConsumeBatchesAsync(long warehouseId, long partId, decimal qty,
        string? batchNo, CancellationToken ct = default)
    {
        if (qty <= 0) throw new DomainException("批次扣减数量必须大于0");
        var result = new List<BatchConsumeLine>();
        if (!string.IsNullOrWhiteSpace(batchNo))
        {
            var batch = await hr.GetBatchAsync(warehouseId, partId, batchNo.Trim(), ct)
                ?? throw new DomainException($"批次 {batchNo} 不存在");
            if (batch.Qty < qty)
                throw new DomainException($"批次 {batch.BatchNo} 库存不足（余 {batch.Qty}，需 {qty}）");
            var cost = batch.CostPrice;
            batch.Outbound(qty);
            result.Add(new BatchConsumeLine(batch.BatchNo, qty, cost));
            return result;
        }
        var remaining = qty;
        var batches = await hr.ListAvailableBatchesAsync(warehouseId, partId, ct);
        foreach (var b in batches)
        {
            if (remaining <= 0) break;
            var take = Math.Min(b.Qty, remaining);
            if (take <= 0) continue;
            var cost = b.CostPrice;
            b.Outbound(take);
            result.Add(new BatchConsumeLine(b.BatchNo, take, cost));
            remaining -= take;
        }
        if (remaining > 0)
            throw new DomainException($"批次库存不足（可用批次合计 {qty - remaining}，需 {qty}）");
        return result;
    }

    public async Task ReturnBatchAsync(long warehouseId, long partId, string batchNo, decimal qty,
        decimal unitCost, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(batchNo)) return;
        var batch = await hr.GetBatchAsync(warehouseId, partId, batchNo, ct);
        if (batch is null)
        {
            batch = new StockBatch { WarehouseId = warehouseId, PartId = partId, BatchNo = batchNo };
            await hr.AddBatchAsync(batch, ct);
        }
        batch.Inbound(qty, unitCost);
    }

    public async Task<List<BatchDto>> ListBatchesAsync(long? warehouseId, long? partId,
        CancellationToken ct = default)
    {
        var whId = warehouseId ?? await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未指定仓库且无默认仓");
        var wh = await hr.GetWarehouseTrackedAsync(whId, ct);
        var batches = await hr.ListBatchesAsync(whId, partId, ct);
        var result = new List<BatchDto>();
        foreach (var b in batches)
        {
            var part = await partRepo.GetByIdAsync(b.PartId, ct);
            result.Add(new BatchDto(b.Id, b.WarehouseId, wh?.Name ?? $"#{b.WarehouseId}", b.PartId,
                part?.PartNo ?? $"#{b.PartId}", part?.Name ?? $"#{b.PartId}", b.BatchNo, b.Qty, b.CostPrice,
                b.ProductionDate, b.ExpireDate));
        }
        return result;
    }

    /// 工单领料时核销报价确认阶段锁定的库存（释放锁定量并标记锁货已消耗）
    public async Task ConsumeWorkOrderLocksAsync(long woId, long warehouseId, long partId, decimal qty,
        CancellationToken ct = default)
    {
        if (qty <= 0) return;
        var locks = (await hr.ListLocksByWoAsync(woId, ct))
            .Where(l => l.PartId == partId && l.WarehouseId == warehouseId && l.Status == "locked")
            .OrderBy(l => l.Id).ToList();
        if (locks.Count == 0) return;
        var stock = await hr.GetStockTrackedAsync(warehouseId, partId, ct);
        var now = DateTime.Now;
        var remain = qty;
        foreach (var l in locks)
        {
            if (remain <= 0) break;
            var take = Math.Min(l.Qty, remain);
            if (stock is not null && stock.LockedQty >= take) stock.Unlock(take);
            if (take == l.Qty) l.Consume(now, woId);
            else l.Qty -= take;
            remain -= take;
        }
        await uow.SaveChangesAsync(ct);
    }

    // ===== 调拨（申请 / 审批 / 出库 / 在途 / 入库 / 内部结算） =====

    public async Task<StockTransferDto> CreateTransferAsync(CreateTransferInput input,
        CancellationToken ct = default)
    {
        if (!Enum.TryParse<TransferNature>(Normalize(input.Nature), true, out var nature))
            throw new DomainException($"未知调拨性质：{input.Nature}");
        var fromWh = await EnsureWarehouseNotFrozenAsync(input.FromWarehouseId, ct);
        var toWh = await hr.GetWarehouseTrackedAsync(input.ToWarehouseId, ct)
            ?? throw new DomainException($"调入仓 {input.ToWarehouseId} 不存在");
        if (toWh.Id == fromWh.Id) throw new DomainException("调出仓与调入仓不能相同");
        if (toWh.WarehouseType != "normal") throw new DomainException("调入仓必须为正常仓");
        if (toWh.StocktakeFrozen) throw new DomainException($"调入仓 {toWh.Name} 盘点冻结中");
        if (input.Items is null or { Count: 0 }) throw new DomainException("调拨单至少一条明细");

        var transferNo = await hr.NextNoAsync("stock_transfer", "transfer_no",
            "TR" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var t = StockTransfer.Create(transferNo, fromWh.Id, toWh.Id, fromWh.StoreId, toWh.StoreId, nature,
            input.OperatorId, input.Remark);
        foreach (var i in input.Items)
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct)
                ?? throw new DomainException($"配件 {i.PartId} 不存在");
            if (part.SerialManaged) throw new DomainException($"{part.Name} 为序列号件，暂不支持调拨");
            t.AddItem(i.PartId, string.IsNullOrWhiteSpace(i.BatchNo) ? null : i.BatchNo.Trim(), i.Qty);
        }
        await hr.AddTransferAsync(t, ct);
        await uow.SaveChangesAsync(ct);
        return await ToTransferDtoAsync(t, ct);
    }

    public async Task<StockTransferDto> SubmitTransferAsync(long id, string? reason, long operatorId,
        CancellationToken ct = default)
    {
        var t = await hr.GetTransferAsync(id, ct) ?? throw new DomainException($"调拨单 {id} 不存在");
        if (t.Status != TransferStatus.Draft) throw new DomainException("只有草稿状态的调拨单可提交审批");
        if (await approvalRepo.HasPendingAsync("transfer", t.Id, ct))
            throw new DomainException("该调拨单已有待审批的审批单");
        var snapshot = Json(new
        {
            transferId = t.Id, t.TransferNo, t.FromWarehouseId, t.ToWarehouseId, t.FromStoreId, t.ToStoreId,
            nature = WorkOrder.Db(t.Nature),
            items = t.Items.Select(i => new { i.PartId, i.BatchNo, i.Qty }).ToList(),
        });
        var log = ApprovalLog.Submit("transfer", t.Id, t.TransferNo,
            $"调拨单 {t.TransferNo} 提交店长审批", string.IsNullOrWhiteSpace(reason) ? "库存调拨" : reason.Trim(),
            null, new[] { "manager" }, snapshot, operatorId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        t.Submit(log.Id);
        await uow.SaveChangesAsync(ct);
        return await ToTransferDtoAsync(t, ct);
    }

    public async Task<StockTransferDto> OutboundTransferAsync(long id, long operatorId,
        CancellationToken ct = default)
    {
        var t = await hr.GetTransferAsync(id, ct) ?? throw new DomainException($"调拨单 {id} 不存在");
        if (t.FromStoreId != store.StoreId) throw new DomainException("只有调出门店可以办理调拨出库");
        if (t.Status != TransferStatus.Approved) throw new DomainException("调拨单未审批通过，不能出库");
        var fromWh = await EnsureWarehouseNotFrozenAsync(t.FromWarehouseId, ct);
        var transitWh = await hr.GetTransitWarehouseAsync(t.FromStoreId, ct)
            ?? throw new DomainException("调出门店未配置在途虚拟仓");
        var now = DateTime.Now;

        foreach (var item in t.Items.OrderBy(i => i.Id))
        {
            var part = await partRepo.GetByIdAsync(item.PartId, ct)
                ?? throw new DomainException($"配件 {item.PartId} 不存在");
            var stock = await stockRepo.GetAsync(t.FromWarehouseId, item.PartId, ct)
                ?? throw new DomainException($"调出仓无 {part.Name} 库存记录");
            string? batchNo = item.BatchNo;
            var consumedBatches = new List<BatchConsumeLine>();
            if (part.BatchManaged)
            {
                consumedBatches = await ConsumeBatchesAsync(t.FromWarehouseId, item.PartId, item.Qty,
                    string.IsNullOrWhiteSpace(item.BatchNo) ? null : item.BatchNo, ct);
                batchNo = consumedBatches.Count == 1
                    ? consumedBatches[0].BatchNo
                    : string.Join(",", consumedBatches.Select(c => c.BatchNo));
                item.BatchNo = batchNo;
            }
            var cost = stock.ApplyOutbound(item.Qty);
            item.CostPrice = cost;
            item.Amount = Math.Round(item.Qty * cost, 2);

            await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.TransferOut, item.PartId,
                t.FromWarehouseId, -item.Qty, cost, operatorId, "stock_transfer", t.Id, item.Id, null,
                $"调拨出库 {t.TransferNo} → 在途仓", batchNo), ct);

            var transitStock = await GetOrCreateStockAnyStoreAsync(transitWh.Id, item.PartId, ct);
            transitStock.ApplyInbound(item.Qty, cost);
            if (part.BatchManaged && consumedBatches.Count > 0)
            {
                foreach (var c in consumedBatches)
                    await ReturnBatchAsync(transitWh.Id, item.PartId, c.BatchNo, c.Qty, c.CostPrice, ct);
            }
            await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.TransferIn, item.PartId,
                transitWh.Id, item.Qty, cost, operatorId, "stock_transfer", t.Id, item.Id, null,
                $"调拨在途 {t.TransferNo}（源仓 {fromWh.Name}）", batchNo), ct);

            var destStock = await GetOrCreateStockAnyStoreAsync(t.ToWarehouseId, item.PartId, ct);
            if (destStock.StoreId == 0) destStock.StoreId = t.ToStoreId;
        }
        t.MarkOutbound(now);
        await uow.SaveChangesAsync(ct);
        return await ToTransferDtoAsync(t, ct);
    }

    public async Task<StockTransferDto> InboundTransferAsync(long id, long operatorId,
        CancellationToken ct = default)
    {
        var t = await hr.GetTransferAsync(id, ct) ?? throw new DomainException($"调拨单 {id} 不存在");
        if (t.ToStoreId != store.StoreId) throw new DomainException("只有调入门店可以办理调拨入库");
        if (t.Status != TransferStatus.InTransit) throw new DomainException("调拨单不在途，不能入库");
        var destWh = await EnsureWarehouseNotFrozenAsync(t.ToWarehouseId, ct);
        var transitWh = await hr.GetTransitWarehouseAsync(t.FromStoreId, ct)
            ?? throw new DomainException("调出门店未配置在途虚拟仓");
        var now = DateTime.Now;

        foreach (var item in t.Items.OrderBy(i => i.Id))
        {
            var part = await partRepo.GetByIdAsync(item.PartId, ct)
                ?? throw new DomainException($"配件 {item.PartId} 不存在");
            var transitStock = await hr.GetStockAnyStoreTrackedAsync(transitWh.Id, item.PartId, ct)
                ?? throw new DomainException($"在途仓无 {part.Name} 的库存记录");
            if (transitStock.Qty < item.Qty)
                throw new DomainException($"在途仓库存不足（{part.Name} 在途 {transitStock.Qty}，需入库 {item.Qty}）");
            var unitCost = item.CostPrice > 0 ? item.CostPrice : transitStock.AvgCost;
            var outCost = transitStock.ApplyOutbound(item.Qty);

            var destStock = await GetOrCreateStockAnyStoreAsync(destWh.Id, item.PartId, ct);
            destStock.ApplyInbound(item.Qty, unitCost);

            string? batchNo = item.BatchNo;
            if (part.BatchManaged && !string.IsNullOrWhiteSpace(item.BatchNo))
            {
                var single = !item.BatchNo.Contains(',');
                var consumed = await ConsumeBatchesAsync(transitWh.Id, item.PartId, item.Qty,
                    single ? item.BatchNo : null, ct);
                foreach (var c in consumed)
                    await ReturnBatchAsync(destWh.Id, item.PartId, c.BatchNo, c.Qty, c.CostPrice, ct);
                batchNo = consumed.Count > 0 ? consumed[0].BatchNo : item.BatchNo;
            }

            await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.TransferOut, item.PartId, transitWh.Id,
                -item.Qty, outCost, operatorId, "stock_transfer", t.Id, item.Id, null,
                $"调拨在途出库 {t.TransferNo}", batchNo), ct);
            await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.TransferIn, item.PartId, destWh.Id,
                item.Qty, unitCost, operatorId, "stock_transfer", t.Id, item.Id, null,
                $"调拨入库 {t.TransferNo}", batchNo), ct);
        }

        if (t.FromStoreId != t.ToStoreId)
        {
            var existing = await hr.GetInternalSettlementByTransferAsync(t.Id, ct);
            if (existing is null)
            {
                var settleNo = await hr.NextNoAsync("internal_settlement", "settle_no",
                    "IS" + now.ToString("yyyyMM"), 3, ct);
                var amount = Math.Round(t.Items.Sum(i => i.Amount), 2);
                var isettle = InternalSettlement.Create(settleNo, t.Id, t.FromStoreId, t.ToStoreId,
                    now.ToString("yyyy-MM"), amount, t.FromStoreId);
                isettle.Remark = $"调拨单 {t.TransferNo} 内部结算（{WorkOrder.Db(t.Nature)}）";
                await hr.AddInternalSettlementAsync(isettle, ct);
            }
        }
        t.MarkInbound(now);
        await uow.SaveChangesAsync(ct);
        return await ToTransferDtoAsync(t, ct);
    }

    public async Task<List<StockTransferDto>> ListTransfersAsync(CancellationToken ct = default)
    {
        var list = (await hr.ListTransfersAsync(ct))
            .Where(t => t.FromStoreId == store.StoreId || t.ToStoreId == store.StoreId)
            .ToList();
        var result = new List<StockTransferDto>();
        foreach (var t in list) result.Add(await ToTransferDtoAsync(t, ct));
        return result;
    }

    public async Task<StockTransferDto> GetTransferAsync(long id, CancellationToken ct = default)
    {
        var t = await hr.GetTransferAsync(id, ct) ?? throw new DomainException($"调拨单 {id} 不存在");
        return await ToTransferDtoAsync(t, ct);
    }

    public async Task<List<InternalSettlementDto>> ListInternalSettlementsAsync(CancellationToken ct = default) =>
        (await hr.ListInternalSettlementsAsync(ct)).Select(ToInternalSettlementDto).ToList();

    public async Task<InternalSettlementDto> SignInternalSettlementAsync(long id, long userId,
        CancellationToken ct = default)
    {
        var s = await hr.GetInternalSettlementAsync(id, ct)
            ?? throw new DomainException($"内部结算单 {id} 不存在");
        s.Sign(store.StoreId, userId, DateTime.Now);
        await uow.SaveChangesAsync(ct);
        return ToInternalSettlementDto(s);
    }

    // ===== 盘点 =====

    public async Task<StocktakeDto> CreateStocktakeAsync(StocktakeInput input, CancellationToken ct = default)
    {
        if (!Enum.TryParse<StocktakeType>(Normalize(input.Type), true, out var type))
            throw new DomainException($"未知盘点类型：{input.Type}");
        var wh = await hr.GetWarehouseTrackedAsync(input.WarehouseId, ct)
            ?? throw new DomainException($"仓库 {input.WarehouseId} 不存在");
        if (wh.StoreId != store.StoreId) throw new DomainException("只能盘点本门店仓库");
        if (wh.WarehouseType != "normal") throw new DomainException("只能盘点正常仓");
        if (wh.StocktakeFrozen) throw new DomainException($"仓库 {wh.Name} 已处于盘点冻结中");

        wh.StocktakeFrozen = true;
        var no = await hr.NextNoAsync("stocktake", "stocktake_no",
            "PC" + DateTime.Now.ToString("yyyyMMdd"), 3, ct);
        var st = Stocktake.Create(no, type, wh.Id, input.Remark);

        if (type == StocktakeType.Full)
        {
            var stocks = await hr.ListStocksForWarehouseAsync(wh.Id, ct);
            foreach (var s in stocks.OrderBy(s => s.PartId))
                st.AddItem(s.PartId, null, s.Qty, s.AvgCost);
        }
        else
        {
            if (input.PartIds is null or { Count: 0 })
                throw new DomainException("抽盘/循环盘点必须指定配件明细");
            foreach (var partId in input.PartIds.Distinct())
            {
                _ = await partRepo.GetByIdAsync(partId, ct) ?? throw new DomainException($"配件 {partId} 不存在");
                var stock = await hr.GetStockTrackedAsync(wh.Id, partId, ct);
                st.AddItem(partId, null, stock?.Qty ?? 0m, stock?.AvgCost ?? 0m);
            }
        }
        await hr.AddStocktakeAsync(st, ct);
        await uow.SaveChangesAsync(ct);
        return await ToStocktakeDtoAsync(st, wh.Name, ct);
    }

    public async Task<StocktakeDto> RecordStocktakeItemAsync(long stocktakeId, long itemId,
        StocktakeItemUpdateInput input, CancellationToken ct = default)
    {
        var st = await hr.GetStocktakeAsync(stocktakeId, ct)
            ?? throw new DomainException($"盘点单 {stocktakeId} 不存在");
        if (st.Status != StocktakeStatus.Counting) throw new DomainException("只有盘点中的盘点单可以录入实盘数量");
        var item = st.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException($"盘点明细 {itemId} 不存在");
        var category = string.IsNullOrWhiteSpace(input.ReasonCategory) ? null : input.ReasonCategory.Trim().ToLowerInvariant();
        var diff = input.ActualQty - item.BookQty;
        if (diff != 0)
        {
            if (category is null) throw new DomainException("存在盘点差异必须选择差异原因分类");
            if (!StocktakeReasonCategories.Contains(category))
                throw new DomainException($"差异原因分类仅支持：{string.Join('/', StocktakeReasonCategories)}");
        }
        item.SetActual(input.ActualQty, category, input.Reason);
        await uow.SaveChangesAsync(ct);
        var wh = await hr.GetWarehouseTrackedAsync(st.WarehouseId, ct);
        return await ToStocktakeDtoAsync(st, wh?.Name ?? $"#{st.WarehouseId}", ct);
    }

    public async Task<StocktakeDto> SubmitStocktakeAsync(long id, long operatorId, CancellationToken ct = default)
    {
        var st = await hr.GetStocktakeAsync(id, ct) ?? throw new DomainException($"盘点单 {id} 不存在");
        if (st.Status != StocktakeStatus.Counting) throw new DomainException("只有盘点中的盘点单可以提交");
        if (st.Items.Count == 0) throw new DomainException("盘点单没有明细");
        if (st.Items.Any(i => i.ActualQty is null)) throw new DomainException("存在未录入实盘数量的明细，不能提交");
        if (st.Items.Any(i => i.DiffQty != 0 && string.IsNullOrWhiteSpace(i.ReasonCategory)))
            throw new DomainException("存在差异明细未选择差异原因分类，不能提交");

        var diffItems = st.Items.Where(i => i.DiffQty != 0).OrderBy(i => i.Id).ToList();
        if (diffItems.Count == 0)
        {
            st.Submit(null);
            st.Approve(DateTime.Now);
            await UnfreezeWarehouseAsync(st.WarehouseId, ct);
            await uow.SaveChangesAsync(ct);
        }
        else
        {
            if (await approvalRepo.HasPendingAsync("stock_adjust", st.Id, ct))
                throw new DomainException("该盘点单已有待审批的差异调整");
            var diffAmount = Math.Round(diffItems.Sum(i => i.DiffQty * i.CostPrice), 2);
            var snapshot = Json(new
            {
                kind = "stocktake", stocktakeId = st.Id, stocktakeNo = st.StocktakeNo,
                warehouseId = st.WarehouseId,
                items = diffItems.Select(i => new
                {
                    i.Id, i.PartId, i.BookQty, i.ActualQty, i.DiffQty, i.ReasonCategory, i.CostPrice,
                }).ToList(),
            });
            var log = ApprovalLog.Submit("stock_adjust", st.Id, st.StocktakeNo,
                $"盘点单 {st.StocktakeNo} 差异调整审批（{diffItems.Count} 项，差异金额 {diffAmount}）",
                st.Remark ?? "盘点差异调整", null, new[] { "manager" }, snapshot, operatorId);
            await approvalRepo.AddAsync(log, ct);
            await uow.SaveChangesAsync(ct);
            st.Submit(log.Id);
            await uow.SaveChangesAsync(ct);
        }
        var wh = await hr.GetWarehouseTrackedAsync(st.WarehouseId, ct);
        return await ToStocktakeDtoAsync(st, wh?.Name ?? $"#{st.WarehouseId}", ct);
    }

    public async Task ExecuteStocktakeAdjustAsync(ApprovalLog log, long approverId, CancellationToken ct = default)
    {
        Stocktake? st = await hr.GetStocktakeByApprovalAsync(log.Id, ct);
        if (st is null)
        {
            var stId = SnapshotLong(log.SnapshotJson, "stocktakeId");
            st = await hr.GetStocktakeAsync(stId, ct) ?? throw new DomainException($"盘点单 {stId} 不存在");
        }
        if (st.Status != StocktakeStatus.PendingApproval)
            throw new DomainException($"盘点单状态 {WorkOrder.Db(st.Status)} 不能执行差异调整");
        var now = DateTime.Now;
        foreach (var item in st.Items.Where(i => i.DiffQty != 0).OrderBy(i => i.Id))
        {
            var part = await partRepo.GetByIdAsync(item.PartId, ct)
                ?? throw new DomainException($"配件 {item.PartId} 不存在");
            if (item.DiffQty > 0)
            {
                var stock = await GetOrCreateStockAsync(st.WarehouseId, item.PartId, ct);
                var unitCost = item.CostPrice > 0 ? item.CostPrice : stock.AvgCost;
                stock.ApplyInbound(item.DiffQty, unitCost);
                if (part.BatchManaged)
                    await ReturnBatchAsync(st.WarehouseId, item.PartId, "ADJ-" + st.StocktakeNo, item.DiffQty,
                        unitCost, ct);
                await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.AdjustIn, item.PartId, st.WarehouseId,
                    item.DiffQty, unitCost, approverId, "stock_adjust", log.Id, null, null,
                    $"盘点溢余 {st.StocktakeNo}（{item.ReasonCategory}）", item.BatchNo), ct);
            }
            else
            {
                var stock = await stockRepo.GetAsync(st.WarehouseId, item.PartId, ct)
                    ?? throw new DomainException($"仓库无 {part.Name} 库存记录，无法盘亏调整");
                var cost = stock.ApplyOutbound(-item.DiffQty);
                if (part.BatchManaged)
                {
                    var batches = await hr.ListAvailableBatchesAsync(st.WarehouseId, item.PartId, ct);
                    if (batches.Sum(b => b.Qty) >= -item.DiffQty)
                    {
                        var consumed = await ConsumeBatchesAsync(st.WarehouseId, item.PartId, -item.DiffQty,
                            string.IsNullOrWhiteSpace(item.BatchNo) ? null : item.BatchNo, ct);
                        _ = consumed;
                    }
                }
                await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.AdjustOut, item.PartId, st.WarehouseId,
                    item.DiffQty, cost, approverId, "stock_adjust", log.Id, null, null,
                    $"盘点损耗 {st.StocktakeNo}（{item.ReasonCategory}）", item.BatchNo), ct);
            }
        }
        st.Approve(now);
        await UnfreezeWarehouseAsync(st.WarehouseId, ct);
    }

    public async Task RejectStocktakeAsync(Stocktake st, CancellationToken ct = default)
    {
        if (st.Status != StocktakeStatus.PendingApproval) return;
        st.Reject();
        await UnfreezeWarehouseAsync(st.WarehouseId, ct);
    }

    private async Task UnfreezeWarehouseAsync(long warehouseId, CancellationToken ct)
    {
        var wh = await hr.GetWarehouseTrackedAsync(warehouseId, ct);
        if (wh is not null) wh.StocktakeFrozen = false;
    }

    public async Task<List<StocktakeDto>> ListStocktakesAsync(CancellationToken ct = default)
    {
        var list = await hr.ListStocktakesAsync(ct);
        var result = new List<StocktakeDto>();
        foreach (var st in list)
        {
            var wh = await hr.GetWarehouseTrackedAsync(st.WarehouseId, ct);
            result.Add(await ToStocktakeDtoAsync(st, wh?.Name ?? $"#{st.WarehouseId}", ct));
        }
        return result;
    }

    public async Task<StocktakeDto> GetStocktakeAsync(long id, CancellationToken ct = default)
    {
        var st = await hr.GetStocktakeAsync(id, ct) ?? throw new DomainException($"盘点单 {id} 不存在");
        var wh = await hr.GetWarehouseTrackedAsync(st.WarehouseId, ct);
        return await ToStocktakeDtoAsync(st, wh?.Name ?? $"#{st.WarehouseId}", ct);
    }

    private async Task<StockTransferDto> ToTransferDtoAsync(StockTransfer t, CancellationToken ct)
    {
        var fromWh = await hr.GetWarehouseTrackedAsync(t.FromWarehouseId, ct);
        var toWh = await hr.GetWarehouseTrackedAsync(t.ToWarehouseId, ct);
        var items = new List<StockTransferItemDto>();
        foreach (var i in t.Items.OrderBy(x => x.Id))
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct);
            items.Add(new StockTransferItemDto(i.Id, i.PartId, part?.PartNo ?? $"#{i.PartId}",
                part?.Name ?? $"#{i.PartId}", i.BatchNo, i.Qty, i.CostPrice, i.Amount));
        }
        return new StockTransferDto(t.Id, t.TransferNo, t.FromWarehouseId, fromWh?.Name, t.ToWarehouseId,
            toWh?.Name, t.FromStoreId, t.ToStoreId, WorkOrder.Db(t.Nature), WorkOrder.Db(t.Status),
            t.ApplicantId, t.ApproverId, t.ApprovalId, t.InTransitAt, t.InboundAt, t.Remark, t.CreatedAt, items);
    }

    private static InternalSettlementDto ToInternalSettlementDto(InternalSettlement s) => new(s.Id, s.SettleNo,
        s.TransferId, s.FromStoreId, s.ToStoreId, s.Period, s.Amount, WorkOrder.Db(s.Status), s.FromSignedBy,
        s.FromSignedAt, s.ToSignedBy, s.ToSignedAt, s.Remark, s.CreatedAt);

    private async Task<StocktakeDto> ToStocktakeDtoAsync(Stocktake st, string warehouseName,
        CancellationToken ct)
    {
        var items = new List<StocktakeItemDto>();
        foreach (var i in st.Items.OrderBy(x => x.Id))
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct);
            items.Add(new StocktakeItemDto(i.Id, i.PartId, part?.PartNo ?? $"#{i.PartId}",
                part?.Name ?? $"#{i.PartId}", i.BatchNo, i.BookQty, i.ActualQty, i.DiffQty, i.ReasonCategory,
                i.Reason, i.CostPrice));
        }
        return new StocktakeDto(st.Id, st.StocktakeNo, WorkOrder.Db(st.StocktakeType), st.WarehouseId,
            warehouseName, WorkOrder.Db(st.Status), st.Frozen, st.Remark, st.ApprovalId, st.FinishedAt,
            st.CreatedAt, items);
    }
}
