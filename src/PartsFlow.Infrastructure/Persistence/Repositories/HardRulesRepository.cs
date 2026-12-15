using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;
using PartsFlow.Infrastructure.Persistence;

namespace PartsFlow.Infrastructure.Persistence.Repositories;

public class HardRulesRepository(PartsFlowDbContext db, IStoreContext store) : IHardRulesRepository
{
    private static string Snake(Enum e) =>
        Regex.Replace(e.ToString(), "(?<=[a-z0-9])(?=[A-Z])", "_").ToLowerInvariant();

    public Task<WorkOrderInspection?> GetInspectionAsync(long woId, CancellationToken ct = default) =>
        db.WorkOrderInspections.FirstOrDefaultAsync(x => x.WoId == woId, ct);

    public Task AddInspectionAsync(WorkOrderInspection inspection, CancellationToken ct = default)
    {
        db.WorkOrderInspections.Add(inspection);
        return Task.CompletedTask;
    }

    public Task<List<WorkOrderQuality>> ListQualityAsync(long woId, CancellationToken ct = default) =>
        db.WorkOrderQualities.Where(q => q.WoId == woId).OrderBy(q => q.Id).ToListAsync(ct);

    public Task AddQualityAsync(WorkOrderQuality q, CancellationToken ct = default)
    {
        db.WorkOrderQualities.Add(q);
        return Task.CompletedTask;
    }

    public Task<WorkOrder?> GetWorkOrderTrackedAsync(long id, CancellationToken ct = default) =>
        db.WorkOrders.Include(w => w.Items).Include(w => w.StatusLogs).FirstOrDefaultAsync(w => w.Id == id, ct);

    public Task<List<StockLock>> ListActiveLocksAsync(long? woId, long? quotationId, CancellationToken ct = default) =>
        db.StockLocks.AsNoTracking()
            .Where(x => x.Status == "locked"
                && (woId == null || x.WoId == woId || (x.QuotationId != null &&
                    db.Quotations.Any(q => q.Id == x.QuotationId && q.WoId == woId)))
                && (quotationId == null || x.QuotationId == quotationId))
            .OrderBy(x => x.Id).ToListAsync(ct);

    public Task<List<StockLock>> ListLocksByQuotationAsync(long quotationId, CancellationToken ct = default) =>
        db.StockLocks.Where(x => x.QuotationId == quotationId && x.Status == "locked").OrderBy(x => x.Id)
            .ToListAsync(ct);

    public Task<List<StockLock>> ListLocksByWoAsync(long woId, CancellationToken ct = default) =>
        db.StockLocks.Where(x => x.WoId == woId && x.Status == "locked").OrderBy(x => x.Id).ToListAsync(ct);

    public Task AddLockAsync(StockLock stockLock, CancellationToken ct = default)
    {
        db.StockLocks.Add(stockLock);
        return Task.CompletedTask;
    }

    public Task<List<StockTxn>> ListWoMaterialTxnsAsync(long woId, CancellationToken ct = default) =>
        db.StockTxns.AsNoTracking()
            .Where(t => t.BizType == "work_order" && t.BizId == woId
                && (t.TxnType == StockTxnType.WoIssue || t.TxnType == StockTxnType.WoReturn))
            .OrderBy(t => t.Id).ToListAsync(ct);

    public Task<Settlement?> GetActiveSettlementAsync(string bizType, long bizId, CancellationToken ct = default) =>
        db.Settlements.Include(s => s.Payments)
            .Where(s => s.BizType == bizType && s.BizId == bizId && s.RedFlushedAt == null)
            .OrderByDescending(s => s.Id).FirstOrDefaultAsync(ct);

    public Task<Stock?> GetStockTrackedAsync(long warehouseId, long partId, CancellationToken ct = default) =>
        db.Stocks.FirstOrDefaultAsync(s => s.WarehouseId == warehouseId && s.PartId == partId, ct);

    public Task<Stock?> GetStockAnyStoreTrackedAsync(long warehouseId, long partId,
        CancellationToken ct = default)
    {
        var local = db.Stocks.Local.FirstOrDefault(s => s.WarehouseId == warehouseId && s.PartId == partId);
        return local is not null
            ? Task.FromResult<Stock?>(local)
            : db.Stocks.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.WarehouseId == warehouseId && s.PartId == partId && s.DeletedAt == null, ct);
    }

    public async Task<List<WarehouseStockOption>> GetOtherWarehouseStockAsync(long partId,
        long excludeWarehouseId, CancellationToken ct = default) =>
        await (from s in db.Stocks.IgnoreQueryFilters().AsNoTracking()
               join w in db.Warehouses.IgnoreQueryFilters().AsNoTracking() on s.WarehouseId equals w.Id
               where s.DeletedAt == null && w.DeletedAt == null
                     && s.PartId == partId && s.WarehouseId != excludeWarehouseId
                     && w.WarehouseType == "normal" && s.Qty - s.LockedQty > 0
               select new WarehouseStockOption(s.WarehouseId, w.Name, s.Qty - s.LockedQty))
            .ToListAsync(ct);

    public async Task<List<PartOptionRow>> FindSubstitutePartsAsync(string keyword, long excludePartId,
        CancellationToken ct = default)
    {
        var q = db.Parts.AsNoTracking().Where(p => p.IsActive && p.Id != excludePartId);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(p => p.Name.Contains(k) || p.PartNo.Contains(k)
                || (p.Alias != null && p.Alias.Contains(k)));
        }
        return await q.OrderBy(p => p.PartNo).Take(5)
            .Select(p => new PartOptionRow(p.Id, p.PartNo, p.Name, p.RetailPrice,
                db.Stocks.Where(s => s.PartId == p.Id).Sum(s => (decimal?)(s.Qty - s.LockedQty)) ?? 0m))
            .ToListAsync(ct);
    }

    public Task<Quotation?> GetQuotationTrackedAsync(long id, CancellationToken ct = default) =>
        db.Quotations.Include(q => q.Items).FirstOrDefaultAsync(q => q.Id == id, ct);

    public Task<List<QuotationVersion>> ListVersionsAsync(long quotationId, CancellationToken ct = default) =>
        db.QuotationVersions.AsNoTracking().Where(v => v.QuotationId == quotationId)
            .OrderByDescending(v => v.VersionNo).ToListAsync(ct);

    public Task AddVersionAsync(QuotationVersion version, CancellationToken ct = default)
    {
        db.QuotationVersions.Add(version);
        return Task.CompletedTask;
    }

    public Task<QuotationVersion?> GetVersionTrackedAsync(long quotationId, int versionNo,
        CancellationToken ct = default) =>
        db.QuotationVersions.FirstOrDefaultAsync(v => v.QuotationId == quotationId && v.VersionNo == versionNo, ct);

    public Task AddTaxLineAsync(SettlementTaxLine line, CancellationToken ct = default)
    {
        db.SettlementTaxLines.Add(line);
        return Task.CompletedTask;
    }

    public Task<List<SettlementTaxLine>> ListTaxLinesAsync(long settlementId, CancellationToken ct = default) =>
        db.SettlementTaxLines.AsNoTracking().Where(x => x.SettlementId == settlementId).OrderBy(x => x.Id)
            .ToListAsync(ct);

    public async Task<List<PaySummaryRow>> GetPaySummaryAsync(DateOnly date, CancellationToken ct = default)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        var rows = await (from p in db.SettlementPayments.AsNoTracking()
                          join s in db.Settlements.AsNoTracking() on p.SettlementId equals s.Id
                          where s.DeletedAt == null && s.RedFlushedAt == null
                                && p.PaidAt >= start && p.PaidAt < end
                          select new { p.PayMethod, p.Amount }).ToListAsync(ct);
        return rows.GroupBy(r => Snake(r.PayMethod))
            .Select(g => new PaySummaryRow(g.Key, Math.Round(g.Sum(x => x.Amount), 2), g.Count()))
            .OrderBy(r => r.PayMethod).ToList();
    }

    public Task<DailyClose?> FindDailyCloseAsync(DateOnly date, string shift, CancellationToken ct = default) =>
        db.DailyCloses.FirstOrDefaultAsync(x => x.CloseDate == date && x.ShiftName == shift, ct);

    public Task<List<DailyClose>> ListDailyClosesAsync(CancellationToken ct = default) =>
        db.DailyCloses.AsNoTracking().OrderByDescending(x => x.CloseDate).ThenByDescending(x => x.Id).ToListAsync(ct);

    public Task AddDailyCloseAsync(DailyClose close, CancellationToken ct = default)
    {
        db.DailyCloses.Add(close);
        return Task.CompletedTask;
    }

    public Task<List<SettlementRedflush>> ListRedflushAsync(long? settlementId, CancellationToken ct = default) =>
        db.SettlementRedflushes.AsNoTracking()
            .Where(x => settlementId == null || x.SettlementId == settlementId)
            .OrderByDescending(x => x.Id).ToListAsync(ct);

    public Task AddRedflushAsync(SettlementRedflush redflush, CancellationToken ct = default)
    {
        db.SettlementRedflushes.Add(redflush);
        return Task.CompletedTask;
    }

    public Task<Settlement?> GetSettlementTrackedAsync(long id, CancellationToken ct = default) =>
        db.Settlements.Include(s => s.Payments).FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<string> NextNoAsync(string table, string column, string prefix, int digits,
        CancellationToken ct = default)
    {
        var max = await db.Database
            .SqlQueryRaw<string>(
                $"SELECT {column} AS Value FROM {table} WHERE {column} LIKE '{prefix}%' ORDER BY {column} DESC LIMIT 1")
            .FirstOrDefaultAsync(ct);
        var seq = 1;
        if (max is not null && max.Length > prefix.Length && int.TryParse(max[prefix.Length..], out var n))
            seq = n + 1;
        return prefix + seq.ToString("D" + digits);
    }

    public Task<PurchaseRequisition?> GetRequisitionAsync(long id, CancellationToken ct = default) =>
        db.PurchaseRequisitions.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<PurchaseRequisition>> ListRequisitionsAsync(CancellationToken ct = default) =>
        db.PurchaseRequisitions.AsNoTracking().Include(r => r.Items).OrderByDescending(r => r.Id)
            .ToListAsync(ct);

    public Task AddRequisitionAsync(PurchaseRequisition req, CancellationToken ct = default)
    {
        db.PurchaseRequisitions.Add(req);
        return Task.CompletedTask;
    }

    public Task AddReceiptAsync(PurchaseReceipt receipt, CancellationToken ct = default)
    {
        db.PurchaseReceipts.Add(receipt);
        return Task.CompletedTask;
    }

    public Task<PurchaseReceipt?> GetReceiptAsync(long id, CancellationToken ct = default) =>
        db.PurchaseReceipts.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<PurchaseReceipt>> ListReceiptsByPoAsync(long poId, CancellationToken ct = default) =>
        db.PurchaseReceipts.AsNoTracking().Include(r => r.Items.Where(it => it.DeletedAt == null))
            .Where(r => r.PoId == poId).OrderBy(r => r.Id).ToListAsync(ct);

    public Task<PurchaseInbound?> GetInboundAsync(long id, CancellationToken ct = default) =>
        db.PurchaseInbounds.Include(i => i.Items).FirstOrDefaultAsync(i => i.Id == id, ct);

    public Task<List<PurchaseInbound>> ListInboundsByPoAsync(long poId, CancellationToken ct = default) =>
        db.PurchaseInbounds.AsNoTracking().Include(i => i.Items.Where(it => it.DeletedAt == null))
            .Where(i => i.PoId == poId).OrderBy(i => i.Id).ToListAsync(ct);

    public Task AddInboundAsync(PurchaseInbound inbound, CancellationToken ct = default)
    {
        db.PurchaseInbounds.Add(inbound);
        return Task.CompletedTask;
    }

    public Task<List<PurchaseInboundItem>> ListInboundItemsAsync(long poId, CancellationToken ct = default) =>
        (from it in db.PurchaseInboundItems.AsNoTracking()
         join h in db.PurchaseInbounds.AsNoTracking() on it.InboundId equals h.Id
         where h.PoId == poId
         select it).OrderBy(it => it.Id).ToListAsync(ct);

    public Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken ct = default)
    {
        db.PurchaseInvoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task<List<PurchaseInvoice>> ListInvoicesByPoAsync(long poId, CancellationToken ct = default) =>
        db.PurchaseInvoices.AsNoTracking().Where(i => i.PoId == poId).OrderBy(i => i.Id).ToListAsync(ct);

    public Task<PurchasePayable?> GetPayableAsync(long id, CancellationToken ct = default) =>
        db.PurchasePayables.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<PurchasePayable>> ListPayablesAsync(long? poId, CancellationToken ct = default) =>
        db.PurchasePayables.AsNoTracking().Where(p => poId == null || p.PoId == poId)
            .OrderByDescending(p => p.Id).ToListAsync(ct);

    public Task AddPayableAsync(PurchasePayable payable, CancellationToken ct = default)
    {
        db.PurchasePayables.Add(payable);
        return Task.CompletedTask;
    }

    public Task AddPaymentAsync(PurchasePayment payment, CancellationToken ct = default)
    {
        db.PurchasePayments.Add(payment);
        return Task.CompletedTask;
    }

    public Task<List<PurchasePayment>> ListPaymentsAsync(long? payableId, CancellationToken ct = default) =>
        db.PurchasePayments.AsNoTracking().Where(p => payableId == null || p.PayableId == payableId)
            .OrderByDescending(p => p.Id).ToListAsync(ct);

    public Task<PurchaseReturn?> GetPurchaseReturnAsync(long id, CancellationToken ct = default) =>
        db.PurchaseReturns.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<PurchaseReturn>> ListPurchaseReturnsAsync(CancellationToken ct = default) =>
        db.PurchaseReturns.AsNoTracking().Include(r => r.Items).OrderByDescending(r => r.Id).ToListAsync(ct);

    public Task AddPurchaseReturnAsync(PurchaseReturn ret, CancellationToken ct = default)
    {
        db.PurchaseReturns.Add(ret);
        return Task.CompletedTask;
    }

    public async Task<decimal> GetReturnedQtyAsync(long inboundItemId, CancellationToken ct = default) =>
        await db.PurchaseReturnItems.AsNoTracking().Where(i => i.InboundItemId == inboundItemId)
            .SumAsync(i => (decimal?)i.Qty, ct) ?? 0m;

    public Task<List<PurchaseInboundItem>> ListInboundItemsByInboundAsync(long inboundId,
        CancellationToken ct = default) =>
        db.PurchaseInboundItems.AsNoTracking().Where(i => i.InboundId == inboundId).OrderBy(i => i.Id)
            .ToListAsync(ct);

    public Task<string?> GetConfigAsync(string key, CancellationToken ct = default) =>
        db.SysConfigs.AsNoTracking().Where(c => c.ConfigKey == key).Select(c => c.ConfigValue)
            .FirstOrDefaultAsync(ct);

    public async Task SetConfigAsync(string key, string value, string? remark, CancellationToken ct = default)
    {
        var row = await db.SysConfigs.FirstOrDefaultAsync(c => c.ConfigKey == key, ct);
        if (row is null)
            db.SysConfigs.Add(new SysConfig { ConfigKey = key, ConfigValue = value, Remark = remark });
        else
        {
            row.ConfigValue = value;
            if (remark is not null) row.Remark = remark;
        }
    }

    public async Task<List<PartPriceHistoryRow>> GetPurchasePriceHistoryAsync(
        IReadOnlyCollection<long> partIds, CancellationToken ct = default)
    {
        if (partIds.Count == 0) return new List<PartPriceHistoryRow>();
        var ids = partIds.ToList();
        var rows = await (from po in db.PurchaseOrders.AsNoTracking()
                          join it in db.PurchaseOrderItems.AsNoTracking() on po.Id equals it.PoId
                          where ids.Contains(it.PartId) && po.Status != PoStatus.Cancelled
                          select new { it.PartId, it.UnitPrice, po.OrderDate, poId = po.Id })
            .ToListAsync(ct);
        var partNames = await db.Parts.AsNoTracking().Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        return rows.GroupBy(r => r.PartId).Select(g =>
        {
            var ordered = g.OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.poId).ToList();
            return new PartPriceHistoryRow(g.Key, partNames.GetValueOrDefault(g.Key, $"#{g.Key}"),
                ordered.First().UnitPrice, g.Min(x => x.UnitPrice), g.Max(x => x.UnitPrice),
                g.Select(x => x.poId).Distinct().Count());
        }).ToList();
    }

    public Task<SalesReturn?> GetSalesReturnAsync(long id, CancellationToken ct = default) =>
        db.SalesReturns.Include(r => r.Items).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<SalesReturn>> ListSalesReturnsAsync(CancellationToken ct = default) =>
        db.SalesReturns.AsNoTracking().Include(r => r.Items).OrderByDescending(r => r.Id).ToListAsync(ct);

    public Task AddSalesReturnAsync(SalesReturn ret, CancellationToken ct = default)
    {
        db.SalesReturns.Add(ret);
        return Task.CompletedTask;
    }

    public Task<StockTxn?> GetLastSaleOutTxnAsync(long soItemId, long partId, CancellationToken ct = default) =>
        db.StockTxns.AsNoTracking()
            .Where(t => t.TxnType == StockTxnType.SaleOut && t.RefItemId == soItemId && t.PartId == partId)
            .OrderByDescending(t => t.Id).FirstOrDefaultAsync(ct);

    public async Task<long?> GetRedflushedSettlementIdAsync(string bizType, long bizId,
        CancellationToken ct = default) =>
        await db.Settlements.AsNoTracking()
            .Where(s => s.BizType == bizType && s.BizId == bizId && s.RedFlushedAt != null)
            .OrderByDescending(s => s.Id).Select(s => (long?)s.Id).FirstOrDefaultAsync(ct);

    public async Task<int?> GetOldestCreditDaysAsync(long customerId, CancellationToken ct = default)
    {
        var oldest = await db.Settlements.AsNoTracking()
            .Where(s => s.CustomerId == customerId && s.Status == SettlementStatus.Credit
                && s.RedFlushedAt == null)
            .OrderBy(s => s.Id).Select(s => new { s.SettledAt, s.CreatedAt })
            .FirstOrDefaultAsync(ct);
        if (oldest is null) return null;
        var since = oldest.SettledAt ?? oldest.CreatedAt;
        return Math.Max(0, (int)(DateTime.Now - since).TotalDays);
    }

    public Task<List<StockBatch>> ListBatchesAsync(long warehouseId, long? partId, CancellationToken ct = default) =>
        db.StockBatches.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.DeletedAt == null && b.WarehouseId == warehouseId
                        && (partId == null || b.PartId == partId))
            .OrderBy(b => b.PartId).ThenBy(b => b.ExpireDate ?? DateOnly.MaxValue)
            .ThenBy(b => b.ProductionDate ?? DateOnly.MaxValue).ThenBy(b => b.Id).ToListAsync(ct);

    public Task<StockBatch?> GetBatchAsync(long warehouseId, long partId, string batchNo,
        CancellationToken ct = default) =>
        db.StockBatches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.WarehouseId == warehouseId
            && b.PartId == partId && b.BatchNo == batchNo && b.DeletedAt == null, ct);

    public Task AddBatchAsync(StockBatch batch, CancellationToken ct = default)
    {
        db.StockBatches.Add(batch);
        return Task.CompletedTask;
    }

    public Task<List<StockBatch>> ListAvailableBatchesAsync(long warehouseId, long partId,
        CancellationToken ct = default) =>
        db.StockBatches.IgnoreQueryFilters().Where(b => b.DeletedAt == null && b.WarehouseId == warehouseId
            && b.PartId == partId && b.Qty > 0)
            .OrderBy(b => b.ExpireDate ?? DateOnly.MaxValue)
            .ThenBy(b => b.ProductionDate ?? DateOnly.MaxValue).ThenBy(b => b.Id).ToListAsync(ct);

    public Task<StockTransfer?> GetTransferAsync(long id, CancellationToken ct = default) =>
        db.StockTransfers.IgnoreQueryFilters().Include(t => t.Items).FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<List<StockTransfer>> ListTransfersAsync(CancellationToken ct = default)
    {
        var storeId = store.StoreId;
        return await db.StockTransfers.IgnoreQueryFilters().AsNoTracking()
            .Include(t => t.Items)
            .Where(t => t.DeletedAt == null && (t.FromStoreId == storeId || t.ToStoreId == storeId))
            .OrderByDescending(t => t.Id).ToListAsync(ct);
    }

    public async Task<List<StockTransferItem>> ListInTransitItemsAsync(long toStoreId, CancellationToken ct = default)
    {
        return await (from it in db.StockTransferItems.IgnoreQueryFilters().AsNoTracking()
                      join t in db.StockTransfers.IgnoreQueryFilters().AsNoTracking() on it.TransferId equals t.Id
                      where t.ToStoreId == toStoreId && t.Status == TransferStatus.InTransit
                            && it.DeletedAt == null && t.DeletedAt == null
                      select it).ToListAsync(ct);
    }

    public Task AddTransferAsync(StockTransfer transfer, CancellationToken ct = default)
    {
        db.StockTransfers.Add(transfer);
        return Task.CompletedTask;
    }

    public Task<InternalSettlement?> GetInternalSettlementAsync(long id, CancellationToken ct = default) =>
        db.InternalSettlements.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<InternalSettlement?> GetInternalSettlementByTransferAsync(long transferId,
        CancellationToken ct = default) =>
        db.InternalSettlements.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TransferId == transferId, ct);

    public async Task<List<InternalSettlement>> ListInternalSettlementsAsync(CancellationToken ct = default)
    {
        var storeId = store.StoreId;
        return await db.InternalSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.DeletedAt == null && (s.FromStoreId == storeId || s.ToStoreId == storeId))
            .OrderByDescending(s => s.Id).ToListAsync(ct);
    }

    public Task AddInternalSettlementAsync(InternalSettlement settlement, CancellationToken ct = default)
    {
        db.InternalSettlements.Add(settlement);
        return Task.CompletedTask;
    }

    public Task<Warehouse?> GetTransitWarehouseAsync(long storeId, CancellationToken ct = default) =>
        db.Warehouses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(w => w.StoreId == storeId && w.WarehouseType == "transit"
                                      && w.DeletedAt == null, ct);

    public Task<List<WarehouseStoreOption>> ListAllNormalWarehousesAsync(CancellationToken ct = default) =>
        (from w in db.Warehouses.IgnoreQueryFilters().AsNoTracking()
         join s in db.Stores.AsNoTracking() on w.StoreId equals s.Id into sg
         from s in sg.DefaultIfEmpty()
         where w.DeletedAt == null && w.WarehouseType == "normal"
         orderby w.StoreId, w.Id
         select new WarehouseStoreOption(w.Id, w.Name, w.WarehouseCode, w.StoreId,
             s == null ? null : s.Name, w.IsDefault)).ToListAsync(ct);

    public Task<Stocktake?> GetStocktakeAsync(long id, CancellationToken ct = default) =>
        db.Stocktakes.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<List<Stocktake>> ListStocktakesAsync(CancellationToken ct = default) =>
        db.Stocktakes.AsNoTracking().Include(s => s.Items).OrderByDescending(s => s.Id).ToListAsync(ct);

    public Task AddStocktakeAsync(Stocktake stocktake, CancellationToken ct = default)
    {
        db.Stocktakes.Add(stocktake);
        return Task.CompletedTask;
    }

    public Task<List<Stock>> ListStocksForWarehouseAsync(long warehouseId, CancellationToken ct = default) =>
        db.Stocks.AsNoTracking().Where(s => s.WarehouseId == warehouseId && s.Qty > 0).OrderBy(s => s.PartId)
            .ToListAsync(ct);

    public Task<Warehouse?> GetWarehouseTrackedAsync(long id, CancellationToken ct = default) =>
        db.Warehouses.IgnoreQueryFilters().FirstOrDefaultAsync(w => w.Id == id && w.DeletedAt == null, ct);

    public Task<Stocktake?> GetStocktakeByApprovalAsync(long approvalId, CancellationToken ct = default) =>
        db.Stocktakes.Include(s => s.Items).FirstOrDefaultAsync(s => s.ApprovalId == approvalId, ct);

    public async Task<List<ApprovalLog>> ListApprovalsByTabAsync(string tab, long userId, string? bizType,
        CancellationToken ct = default)
    {
        var q = db.Approvals.AsNoTracking().Where(a => bizType == null || a.BizType == bizType);
        switch (tab)
        {
            case "initiated":
                return await q.Where(a => a.RequesterId == userId).OrderByDescending(a => a.Id).ToListAsync(ct);
            case "done":
            {
                var all = await q.OrderByDescending(a => a.Id).ToListAsync(ct);
                return all.Where(a => a.Chain.Any(s => s.ApproverId == userId && s.DecidedAt != null)).ToList();
            }
            case "cc":
            {
                var ids = await db.ApprovalCcs.AsNoTracking().Where(c => c.UserId == userId)
                    .Select(c => c.ApprovalId).ToListAsync(ct);
                return await q.Where(a => ids.Contains(a.Id)).OrderByDescending(a => a.Id).ToListAsync(ct);
            }
            default: // pending
            {
                var roles = await (from ur in db.UserRoles
                                   join r in db.Roles on ur.RoleId equals r.Id
                                   where ur.UserId == userId
                                   select r.RoleCode).ToListAsync(ct);
                var isManager = roles.Contains("manager");
                var list = await q.Where(a => a.Status == ApprovalStatus.Pending)
                    .OrderByDescending(a => a.Id).ToListAsync(ct);
                return list.Where(a =>
                {
                    try { return isManager || roles.Contains(a.CurrentRoleCode); }
                    catch { return false; }
                }).ToList();
            }
        }
    }

    public Task AddCcAsync(ApprovalCc cc, CancellationToken ct = default)
    {
        db.ApprovalCcs.Add(cc);
        return Task.CompletedTask;
    }

    public Task<List<ApprovalCc>> ListCcAsync(long approvalId, CancellationToken ct = default) =>
        db.ApprovalCcs.AsNoTracking().Where(c => c.ApprovalId == approvalId).ToListAsync(ct);

    public Task<Customer?> GetCustomerTrackedAsync(long id, CancellationToken ct = default) =>
        db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task MergeCustomerAsync(long sourceId, long targetId, CancellationToken ct = default)
    {
        var source = await db.Customers.FirstOrDefaultAsync(c => c.Id == sourceId, ct)
            ?? throw new DomainException($"客户 {sourceId} 不存在");
        await db.Vehicles.IgnoreQueryFilters().Where(v => v.CustomerId == sourceId)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.CustomerId, targetId), ct);
        source.MergedIntoId = targetId;
        source.Remark = $"{source.Remark} 已合并至客户#{targetId}".Trim();
    }

    public Task<Part?> GetPartTrackedAsync(long id, CancellationToken ct = default) =>
        db.Parts.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task AddPricePolicyAsync(PartPricePolicy policy, CancellationToken ct = default)
    {
        db.PartPricePolicies.Add(policy);
        return Task.CompletedTask;
    }

    public Task AddAuditAsync(AuditLog log, CancellationToken ct = default)
    {
        db.AuditLogs.Add(log);
        return Task.CompletedTask;
    }

    public async Task<PagedResult<AuditLogRow>> ListAuditLogsAsync(string? bizType, string? keyword,
        DateTime? from, DateTime? to, int page, int size, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (size is < 1 or > 100) size = 20;
        var q = db.AuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(bizType)) q = q.Where(a => a.BizType == bizType);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(a => a.Summary.Contains(k) || a.Action.Contains(k)
                || (a.BizNo != null && a.BizNo.Contains(k)));
        }
        if (from.HasValue) q = q.Where(a => a.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(a => a.CreatedAt < to.Value);
        var total = await q.CountAsync(ct);
        var raw = await (from a in q
                         join u in db.AppUsers.AsNoTracking() on a.OperatorId equals (long?)u.Id into uj
                         from u in uj.DefaultIfEmpty()
                         orderby a.Id descending
                         select new { a, OperatorName = u == null ? null : u.RealName })
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        var rows = raw.Select(x => new AuditLogRow(x.a.Id, x.a.BizType, x.a.BizId, x.a.BizNo,
            x.a.Action, x.a.Summary, x.a.BeforeJson, x.a.AfterJson, x.a.OperatorId, x.OperatorName,
            x.a.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).ToList();
        return new PagedResult<AuditLogRow>(total, rows);
    }
}
