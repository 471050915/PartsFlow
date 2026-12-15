using System.Globalization;
using System.Text.Json;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record ApprovalCcDto(long Id, long ApprovalId, long UserId, string? UserName, DateTime? ReadAt);

public record PriceAdjustInput(long PartId, decimal? RetailPrice, decimal? MinSalePrice,
    DateOnly? EffectiveFrom, string Reason, long OperatorId = 1);

public partial class HardRulesAppService
{
    public async Task<List<ApprovalDto>> ListApprovalsByTabAsync(string? tab, string? bizType,
        CancellationToken ct = default)
    {
        var userId = OperatorId;
        var normalized = string.IsNullOrWhiteSpace(tab) ? "pending" : tab.Trim().ToLowerInvariant();
        var list = await hr.ListApprovalsByTabAsync(normalized, userId, bizType, ct);
        return list.Select(ToApprovalDto).ToList();
    }

    public async Task<List<ApprovalCcDto>> AddCcAsync(long approvalId, List<long> userIds, long operatorId,
        CancellationToken ct = default)
    {
        _ = await approvalRepo.GetAsync(approvalId, ct) ?? throw new DomainException($"审批单 {approvalId} 不存在");
        if (userIds is null or { Count: 0 }) throw new DomainException("请选择抄送人");
        var existing = await hr.ListCcAsync(approvalId, ct);
        var existingIds = existing.Select(c => c.UserId).ToHashSet();
        foreach (var uid in userIds.Distinct())
        {
            if (existingIds.Contains(uid)) continue;
            await hr.AddCcAsync(new ApprovalCc { ApprovalId = approvalId, UserId = uid }, ct);
        }
        await uow.SaveChangesAsync(ct);
        return await ListCcAsync(approvalId, ct);
    }

    public async Task<List<ApprovalCcDto>> ListCcAsync(long approvalId, CancellationToken ct = default)
    {
        var ccs = await hr.ListCcAsync(approvalId, ct);
        var employees = await masterRepo.ListEmployeesAsync(ct);
        var names = employees.ToDictionary(e => e.Id, e => e.RealName);
        return ccs.Select(c => new ApprovalCcDto(c.Id, c.ApprovalId, c.UserId,
            names.GetValueOrDefault(c.UserId), c.ReadAt)).ToList();
    }

    public Task<int?> GetOldestCreditDaysAsync(long customerId, CancellationToken ct = default) =>
        hr.GetOldestCreditDaysAsync(customerId, ct);

    public async Task<ApprovalDto> SubmitVoidRedflushAsync(long settlementId, string reason, long requesterId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("红冲原因必填");
        var s = await hr.GetSettlementTrackedAsync(settlementId, ct)
            ?? throw new DomainException($"结算单 {settlementId} 不存在");
        if (s.RedFlushedAt is not null) throw new DomainException("结算单已红冲");
        if (s.Status is SettlementStatus.Unpaid or SettlementStatus.Partial)
            throw new DomainException("未收款结算单不能红冲，请直接作废工单");
        if (await approvalRepo.HasPendingAsync("void_redflush", settlementId, ct))
            throw new DomainException("该结算单已有待审批的红冲申请");
        var snapshot = Json(new
        {
            settlementId = s.Id, s.SettleNo, s.BizType, s.BizId, s.CustomerId, s.Amount,
            paidAmount = s.PaidAmount, status = WorkOrder.Db(s.Status),
            payments = s.Payments.Select(p => new
            {
                payMethod = WorkOrder.Db(p.PayMethod), p.Amount, p.PaidAt,
            }).ToList(),
        });
        var log = ApprovalLog.Submit("void_redflush", s.Id, s.SettleNo,
            $"结算单 {s.SettleNo} 红冲（金额 {s.Amount}，已收 {s.PaidAmount}）",
            reason.Trim(), s.Amount, new[] { "manager" }, snapshot, requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToApprovalDto(log);
    }

    public async Task<ApprovalDto> SubmitPriceAdjustAsync(PriceAdjustInput input, long requesterId,
        CancellationToken ct = default)
    {
        if (input.RetailPrice is null && input.MinSalePrice is null)
            throw new DomainException("零售价与最低售价至少填写一项");
        if (input.RetailPrice is <= 0) throw new DomainException("零售价必须大于0");
        if (input.MinSalePrice is <= 0) throw new DomainException("最低售价必须大于0");
        if (string.IsNullOrWhiteSpace(input.Reason)) throw new DomainException("调价原因必填");
        var part = await hr.GetPartTrackedAsync(input.PartId, ct)
            ?? throw new DomainException($"配件 {input.PartId} 不存在");
        if (await approvalRepo.HasPendingAsync("price_adjust", part.Id, ct))
            throw new DomainException("该配件已有待审批的调价申请");
        var snapshot = Json(new
        {
            partId = part.Id, partNo = part.PartNo, partName = part.Name,
            oldRetailPrice = part.RetailPrice, newRetailPrice = input.RetailPrice,
            minSalePrice = input.MinSalePrice,
            effectiveFrom = (input.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.Today)).ToString("yyyy-MM-dd"),
        });
        var summary = $"配件 {part.PartNo} {part.Name} 调价：" +
            (input.RetailPrice is decimal rp ? $"零售价 {part.RetailPrice} → {rp}；" : "") +
            (input.MinSalePrice is decimal mp ? $"最低售价 → {mp}" : "");
        var log = ApprovalLog.Submit("price_adjust", part.Id, part.PartNo, summary.TrimEnd('；'),
            input.Reason.Trim(), input.RetailPrice ?? input.MinSalePrice, new[] { "manager" },
            snapshot, requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToApprovalDto(log);
    }

    public async Task<ApprovalDto> SubmitCustomerMergeAsync(long sourceId, long targetId, string reason,
        long requesterId, CancellationToken ct = default)
    {
        if (sourceId == targetId) throw new DomainException("不能将客户合并到自身");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("合并原因必填");
        var source = await hr.GetCustomerTrackedAsync(sourceId, ct)
            ?? throw new DomainException($"源客户 {sourceId} 不存在");
        var target = await hr.GetCustomerTrackedAsync(targetId, ct)
            ?? throw new DomainException($"目标客户 {targetId} 不存在");
        if (source.MergedIntoId is not null) throw new DomainException("源客户已合并，不能重复合并");
        if (target.MergedIntoId is not null) throw new DomainException("目标客户已被合并，不能作为合并目标");
        if (await approvalRepo.HasPendingAsync("customer_merge", sourceId, ct))
            throw new DomainException("该客户已有待审批的合并申请");
        var snapshot = Json(new
        {
            sourceId = source.Id, sourceNo = source.CustomerNo, sourceName = source.Name,
            targetId = target.Id, targetNo = target.CustomerNo, targetName = target.Name,
        });
        var log = ApprovalLog.Submit("customer_merge", source.Id, source.CustomerNo,
            $"客户合并：{source.Name}（{source.CustomerNo}）→ {target.Name}（{target.CustomerNo}）",
            reason.Trim(), null, new[] { "manager" }, snapshot, requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToApprovalDto(log);
    }

    /// 终审通过时执行新增审批类型的业务动作（既有 6 类仍由 ApprovalAppService 处理）
    public async Task ExecuteApprovalAsync(ApprovalLog log, long approverId, CancellationToken ct = default)
    {
        switch (log.BizType)
        {
            case "purchase":
            {
                var req = await hr.GetRequisitionAsync(log.BizId, ct)
                    ?? throw new DomainException($"采购申请 {log.BizId} 不存在");
                req.Approve();
                break;
            }
            case "transfer":
            {
                var t = await hr.GetTransferAsync(log.BizId, ct)
                    ?? throw new DomainException($"调拨单 {log.BizId} 不存在");
                t.Approve(approverId);
                break;
            }
            case "void_redflush":
                await RedflushAsync(log.BizId, log.Reason, approverId, log.Id, approverId, ct);
                break;
            case "price_adjust":
            {
                var part = await hr.GetPartTrackedAsync(log.BizId, ct)
                    ?? throw new DomainException($"配件 {log.BizId} 不存在");
                var before = Json(new { part.RetailPrice });
                decimal? newRetail = SnapshotNullableDecimal(log.SnapshotJson, "newRetailPrice");
                decimal? minSale = SnapshotNullableDecimal(log.SnapshotJson, "minSalePrice");
                if (newRetail is decimal rp) part.RetailPrice = rp;
                if (minSale is decimal mp)
                {
                    var effStr = SnapshotString(log.SnapshotJson, "effectiveFrom");
                    var eff = DateOnly.TryParse(effStr, CultureInfo.InvariantCulture, DateTimeStyles.None,
                        out var d) ? d : DateOnly.FromDateTime(DateTime.Today);
                    var policy = new PartPricePolicy
                    {
                        PartId = part.Id, RetailPrice = newRetail ?? part.RetailPrice,
                        MinSalePrice = mp, EffectiveFrom = eff, IsActive = true,
                        Remark = $"审批调价 {log.BizNo}",
                    };
                    await hr.AddPricePolicyAsync(policy, ct);
                }
                await AddAuditAsync("part_price", part.Id, part.PartNo, "approved_adjust",
                    log.Summary, before, Json(new { part.RetailPrice, minSalePrice = minSale }));
                break;
            }
            case "customer_merge":
            {
                var targetId = SnapshotLong(log.SnapshotJson, "targetId");
                await hr.MergeCustomerAsync(log.BizId, targetId, ct);
                await AddAuditAsync("customer", log.BizId, log.BizNo, "merged",
                    $"客户合并至 #{targetId}（审批单 #{log.Id}）", null, log.SnapshotJson);
                break;
            }
            case "stock_adjust":
                if (IsStocktakeSnapshot(log.SnapshotJson))
                    await ExecuteStocktakeAdjustAsync(log, approverId, ct);
                break;
            case "refund":
            case "purchase_mismatch":
                break; // 由业务动作（无单退货/付款）消费审批单
            case "commission_rule":
                await commissionSvc.ApplyApprovedRuleAsync(log, ct);
                break;
            default:
                throw new DomainException($"未知审批业务类型 {log.BizType}");
        }
    }

    /// 驳回后回滚关联业务单状态并解冻相关资源
    public async Task OnApprovalRejectedAsync(ApprovalLog log, CancellationToken ct = default)
    {
        switch (log.BizType)
        {
            case "purchase":
            {
                var req = await hr.GetRequisitionAsync(log.BizId, ct);
                if (req is not null && req.Status == RequisitionStatus.Submitted) req.Reject();
                break;
            }
            case "transfer":
            {
                var t = await hr.GetTransferAsync(log.BizId, ct);
                if (t is not null && t.Status == TransferStatus.PendingApproval) t.Reject();
                break;
            }
            case "stock_adjust":
                if (IsStocktakeSnapshot(log.SnapshotJson))
                {
                    var st = await hr.GetStocktakeByApprovalAsync(log.Id, ct);
                    if (st is null)
                    {
                        var sid = SnapshotLong(log.SnapshotJson, "stocktakeId");
                        st = await hr.GetStocktakeAsync(sid, ct);
                    }
                    if (st is not null && st.Status == StocktakeStatus.PendingApproval)
                        await RejectStocktakeAsync(st, ct);
                }
                break;
        }
    }

    private static bool IsStocktakeSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("kind", out var k)
                   && k.ValueKind == JsonValueKind.String && k.GetString() == "stocktake";
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static decimal? SnapshotNullableDecimal(string? json, string prop)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.Number
               && el.TryGetDecimal(out var v) ? v : null;
    }

    private static ApprovalDto ToApprovalDto(ApprovalLog a) => new(
        a.Id, a.BizType, a.BizId, a.BizNo, a.Summary, a.Reason, a.SnapshotJson, a.Amount,
        WorkOrder.Db(a.Status), a.CurrentStep, a.StepCount, a.CurrentRoleCode, a.RequesterId,
        a.ConsumedAt?.ToString("yyyy-MM-dd HH:mm:ss"), a.ChainJson,
        a.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
}
