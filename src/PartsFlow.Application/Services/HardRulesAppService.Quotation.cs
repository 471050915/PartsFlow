using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record QuotationVersionDto(long Id, long QuotationId, int VersionNo, string Status, string SnapshotJson,
    DateTime CreatedAt);

public record LockCheckLineDto(long? PartId, string ItemName, decimal Qty, decimal Available, bool Ok,
    List<WarehouseStockOption> TransferOptions, List<PartOptionRow> Substitutes, string? UrgentPurchaseHint);

public record LockCheckDto(long QuotationId, bool AllOk, List<LockCheckLineDto> Lines, string Summary);

public partial class HardRulesAppService
{
    public async Task<string> RecordQuotationVersionAsync(Quotation q, string status, CancellationToken ct = default)
    {
        var snapshot = Json(new
        {
            q.Id, q.QuoteNo, status, q.Version, q.CustomerId, q.VehicleId, q.InsurerId,
            q.WoId, q.SourceWoId, q.ValidUntil,
            q.PartsAmount, q.LaborAmount, q.AuxAmount, q.ManageAmount, q.OtherAmount,
            q.TotalAmount, q.ManageFeeRate,
            items = q.Items.Select(i => new
            {
                itemType = WorkOrder.Db(i.ItemType), i.RefId, i.ItemName, i.QualityGrade,
                i.Qty, i.UnitPrice, i.StdHours, i.DiscountRate, i.LineAmount, i.LossAssessFlag,
            }).ToList(),
        });
        await hr.AddVersionAsync(new QuotationVersion
        {
            QuotationId = q.Id, VersionNo = q.Version, SnapshotJson = snapshot, Status = status,
        }, ct);
        await uow.SaveChangesAsync(ct);
        return snapshot;
    }

    public async Task MarkQuotationVersionStatusAsync(Quotation q, string status, CancellationToken ct = default)
    {
        var v = await hr.GetVersionTrackedAsync(q.Id, q.Version, ct);
        if (v is not null)
        {
            v.Status = status;
            await uow.SaveChangesAsync(ct);
        }
    }

    public async Task<List<QuotationVersionDto>> GetQuotationVersionsAsync(long quotationId,
        CancellationToken ct = default)
    {
        var list = await hr.ListVersionsAsync(quotationId, ct);
        return list.Select(v => new QuotationVersionDto(v.Id, v.QuotationId, v.VersionNo, v.Status,
            v.SnapshotJson, v.CreatedAt)).ToList();
    }

    public async Task<LockCheckDto> GetLockCheckAsync(long quotationId, CancellationToken ct = default)
    {
        var q = await hr.GetQuotationTrackedAsync(quotationId, ct)
            ?? throw new DomainException($"报价单 {quotationId} 不存在");
        return await CheckQuotationLocksAsync(q, ct);
    }

    private async Task<LockCheckDto> CheckQuotationLocksAsync(Quotation q, CancellationToken ct)
    {
        var warehouseId = await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未配置默认仓库，无法锁定配件库存");
        var lines = new List<LockCheckLineDto>();
        var groups = q.Items.Where(i => i.ItemType == WorkOrderItemType.Part && i.RefId is not null)
            .GroupBy(i => i.RefId!.Value).ToList();
        foreach (var g in groups)
        {
            var part = await partRepo.GetByIdAsync(g.Key, ct);
            var itemName = part?.Name ?? g.First().ItemName;
            var qty = g.Sum(i => i.Qty);
            var stock = await hr.GetStockTrackedAsync(warehouseId, g.Key, ct);
            var available = stock?.Available ?? 0m;
            var ok = available >= qty;
            var transfers = ok
                ? new List<WarehouseStockOption>()
                : await hr.GetOtherWarehouseStockAsync(g.Key, warehouseId, ct);
            var substitutes = ok
                ? new List<PartOptionRow>()
                : await hr.FindSubstitutePartsAsync(part?.Alias ?? part?.Name ?? itemName, g.Key, ct);
            lines.Add(new LockCheckLineDto(g.Key, itemName, qty, available, ok, transfers, substitutes,
                ok ? null : $"急采：立即发起采购申请 {part?.PartNo ?? ""} {qty}{part?.Unit ?? "件"}"));
        }
        var allOk = lines.All(l => l.Ok);
        var summary = allOk
            ? "库存充足，确认后将立即锁定配件"
            : BuildLockFailureSummary(lines);
        return new LockCheckDto(q.Id, allOk, lines, summary);
    }

    private static string BuildLockFailureSummary(List<LockCheckLineDto> lines)
    {
        var failed = lines.Where(l => !l.Ok).ToList();
        var parts = failed.Select(l =>
            $"{l.ItemName}（需 {l.Qty}，可用 {l.Available}；" +
            $"①调拨：{(l.TransferOptions.Count > 0 ? string.Join("、", l.TransferOptions.Select(t => $"{t.WarehouseName} 可用{t.Available}")) : "无其他仓可用")}；" +
            $"②{l.UrgentPurchaseHint ?? "急采"}；" +
            $"③替代件：{(l.Substitutes.Count > 0 ? string.Join("、", l.Substitutes.Select(s => $"{s.PartNo} {s.Name}")) : "暂无匹配替代件")}）");
        return $"锁定失败 {failed.Count} 项：{string.Join("；", parts)}";
    }

    /// 确认报价：先校验锁货，确认成功立即锁定配件库存并记录版本
    public async Task ConfirmQuotationAsync(Quotation q, string evidenceJson, long operatorId,
        CancellationToken ct = default)
    {
        var check = await CheckQuotationLocksAsync(q, ct);
        if (!check.AllOk) throw new DomainException(check.Summary);
        var warehouseId = await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未配置默认仓库，无法锁定配件库存");
        var now = DateTime.Now;
        q.Confirm(EvidenceJson.Normalize(evidenceJson), now, operatorId);
        foreach (var line in check.Lines)
        {
            var stock = await stockRepo.GetAsync(warehouseId, line.PartId!.Value, ct)
                ?? throw new DomainException($"{line.ItemName} 无库存记录，锁定失败");
            stock.Lock(line.Qty);
            await hr.AddLockAsync(new StockLock
            {
                BizType = "quotation", BizId = q.Id, QuotationId = q.Id, WoId = q.SourceWoId,
                WarehouseId = warehouseId, PartId = line.PartId.Value, Qty = line.Qty, Status = "locked",
            }, ct);
        }
        await MarkQuotationVersionStatusAsync(q, "confirmed", ct);
        await uow.SaveChangesAsync(ct);
    }

    public async Task ReleaseQuotationLocksAsync(long quotationId, string reason, CancellationToken ct = default)
    {
        var locks = await hr.ListLocksByQuotationAsync(quotationId, ct);
        await ReleaseLockRowsAsync(locks, reason, ct);
    }

    public async Task ReleaseWorkOrderLocksAsync(long woId, string reason, CancellationToken ct = default)
    {
        var locks = await hr.ListLocksByWoAsync(woId, ct);
        await ReleaseLockRowsAsync(locks, reason, ct);
    }

    private async Task ReleaseLockRowsAsync(List<StockLock> locks, string reason, CancellationToken ct)
    {
        if (locks.Count == 0) return;
        var now = DateTime.Now;
        foreach (var l in locks)
        {
            var stock = await hr.GetStockTrackedAsync(l.WarehouseId, l.PartId, ct);
            if (stock is not null && stock.LockedQty >= l.Qty) stock.Unlock(l.Qty);
            l.Release(now);
            await AddAuditAsync("stock_lock", l.Id, $"{l.PartId}@{l.WarehouseId}", "released",
                $"释放锁货 {l.Qty}（原因：{reason}）");
        }
        await uow.SaveChangesAsync(ct);
    }

    public async Task AttachLocksToWorkOrderAsync(long quotationId, long woId, CancellationToken ct = default)
    {
        var locks = await hr.ListLocksByQuotationAsync(quotationId, ct);
        if (locks.Count == 0) return;
        foreach (var l in locks) l.WoId = woId;
        await uow.SaveChangesAsync(ct);
    }

    /// 报价确认后转工单：若报价关联了接车工单，直接复用原工单并进入施工
    public async Task<WorkOrder> ConvertQuotationToExistingWorkOrderAsync(Quotation q, WorkOrder wo,
        string action, long operatorId, CancellationToken ct = default)
    {
        if (wo.Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered
            or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException($"工单状态 {WorkOrder.Db(wo.Status)} 不能转施工");
        if (wo.Items.Count == 0)
        {
            foreach (var qItem in q.Items)
            {
                var item = wo.AddItem(qItem.ItemType, qItem.RefId, qItem.ItemName, qItem.Qty,
                    qItem.UnitPrice, qItem.QualityGrade, qItem.DiscountRate);
                item.StdHours = qItem.StdHours;
                item.LossAssessFlag = qItem.LossAssessFlag;
            }
        }
        if (wo.Status != WorkOrderStatus.Working)
        {
            if (wo.Status == WorkOrderStatus.Quoted)
            {
                wo.TransitionTo(WorkOrderStatus.Confirming, "quote_convert", operatorId);
                wo.TransitionTo(WorkOrderStatus.Working, "quote_convert", operatorId, $"报价单 {q.QuoteNo} 转换");
            }
            else
            {
                wo.TransitionTo(WorkOrderStatus.Working, action, operatorId, $"报价单 {q.QuoteNo} 转换");
            }
        }
        q.MarkConverted(wo.Id);
        wo.QuotationId = q.Id;
        await uow.SaveChangesAsync(ct);
        await AttachLocksToWorkOrderAsync(q.Id, wo.Id, ct);
        await MarkQuotationVersionStatusAsync(q, "converted", ct);
        return wo;
    }
}
