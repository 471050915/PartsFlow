using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Commissions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.MemberCards;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record SaveCommissionRuleInput(string RuleName, string CommissionType, string? TargetRole,
    long? TargetUserId, string CalcMode, decimal Rate, DateOnly? EffectiveFrom = null,
    bool IsActive = true, string? Remark = null);

public record CommissionRuleRequestInput(string Action, long? RuleId, SaveCommissionRuleInput Rule, string Reason);

public record RuleRequestResultDto(long ApprovalId, string Summary, string Status);

public record CommissionBatchInput(List<long> Ids);

public record CommissionBatchResultDto(int Updated, decimal TotalAmount, List<long> Ids);

public record CommissionRuleDto(long Id, string RuleName, string CommissionType, string? TargetRole,
    long? TargetUserId, string? TargetUserName, string CalcMode, decimal Rate, DateOnly EffectiveFrom,
    bool IsActive, string? Remark, DateTime CreatedAt, DateTime UpdatedAt);

public record CommissionRecordDto(long Id, long SettlementId, string SettlementNo, string SourceType,
    long SourceId, string SourceNo, long SourceItemId, long UserId, string UserName, string? RoleCode,
    string CommissionType, long? RuleId, string RuleName, decimal BaseAmount, string CalcMode, decimal Rate,
    decimal CommissionAmount, string Status, DateOnly SettleDate, DateTime? ConfirmedAt, long? ConfirmedBy,
    DateTime? PaidAt, long? PaidBy, DateTime? ReversedAt, long? ReversedBy, string? ReverseReason,
    string? Remark, DateTime CreatedAt);

public record CommissionSummaryDto(long UserId, string UserName, long RecordCount, decimal BaseTotal,
    decimal PendingAmount, decimal ConfirmedAmount, decimal PaidAmount, decimal ReversedAmount,
    decimal ActiveAmount);

public class CommissionAppService(
    ICommissionRepository commissionRepo, IWorkOrderRepository woRepo, ISalesOrderRepository soRepo,
    IMemberCardRepository cardRepo, IApprovalRepository approvalRepo, ISearchRepository searchRepo,
    IStoreContext store, IUnitOfWork uow)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private static readonly string[] ValidRoles = { "sa", "tech", "foreman", "keeper", "qc", "finance", "manager" };

    private sealed record Candidate(string SourceType, long SourceId, string SourceNo, long SourceItemId,
        long UserId, string CommissionType, decimal BaseAmount, decimal? FixedAmount = null,
        string? FixedRuleName = null);

    private sealed record RuleSnapshot(string Action, long RuleId, string RuleName, string CommissionType,
        string? TargetRole, long? TargetUserId, string CalcMode, decimal Rate, string? EffectiveFrom,
        bool IsActive, string? Remark);

    private long OperatorId => store.UserId ?? throw new DomainException("缺少 X-Operator-Id 身份头");

    private static string TypeLabel(string type) => type switch
    {
        CommissionType.WoLabor => "工时提成",
        CommissionType.WoPart => "配件提成",
        CommissionType.WoRevenue => "整单产值提成",
        CommissionType.Sales => "销售提成",
        CommissionType.CardSale => "售卡提成",
        _ => type,
    };

    private static string StatusLabel(string status) => status switch
    {
        CommissionStatus.Pending => "待确认",
        CommissionStatus.Confirmed => "已确认",
        CommissionStatus.Paid => "已发放",
        CommissionStatus.Reversed => "已冲回",
        _ => status,
    };

    // ===== 自动计提（结算收款/挂账完成时触发） =====

    public async Task<int> GenerateForSettlementAsync(Settlement settlement, CancellationToken ct = default)
    {
        if (settlement.Status is not (SettlementStatus.Paid or SettlementStatus.Credit)) return 0;
        if (await commissionRepo.ExistsForSettlementAsync(settlement.Id, ct)) return 0;

        var candidates = new List<Candidate>();
        switch (settlement.BizType)
        {
            case "work_order":
            {
                var wo = await woRepo.GetWithItemsAsync(settlement.BizId, ct);
                if (wo is null) break;
                // 返工不计提成（REQ-WO-14）
                if (wo.ReworkFlag || wo.WoType == WorkOrderType.Rework || wo.ParentWoId is not null) break;
                foreach (var item in wo.Items.Where(i => i.Status != WorkOrderItemStatus.Cancelled))
                {
                    var lineAmount = item.LineAmount;
                    if (lineAmount <= 0) continue;
                    if (item.ItemType == WorkOrderItemType.Labor)
                    {
                        if ((item.TechId ?? wo.MainTechId) is long techId)
                            candidates.Add(new("work_order", wo.Id, wo.WoNo, item.Id, techId,
                                CommissionType.WoLabor, lineAmount));
                    }
                    else if (item.ItemType == WorkOrderItemType.Part && wo.SaId is long saId)
                    {
                        candidates.Add(new("work_order", wo.Id, wo.WoNo, item.Id, saId,
                            CommissionType.WoPart, lineAmount));
                    }
                }
                if (wo.SaId is long revenueSa && wo.TotalAmount > 0)
                    candidates.Add(new("work_order", wo.Id, wo.WoNo, 0, revenueSa,
                        CommissionType.WoRevenue, wo.TotalAmount));
                break;
            }
            case "sales_order":
            {
                var so = await soRepo.GetWithItemsAsync(settlement.BizId, ct);
                if (so?.SalesmanId is not long salesman) break;
                foreach (var item in so.Items)
                {
                    var effectiveQty = item.Qty - item.ReturnedQty;
                    if (effectiveQty <= 0) continue;
                    var lineAmount = Math.Round(effectiveQty * item.UnitPrice * item.DiscountRate / 100m, 2);
                    if (lineAmount <= 0) continue;
                    candidates.Add(new("sales_order", so.Id, so.SoNo, item.Id, salesman,
                        CommissionType.Sales, lineAmount));
                }
                break;
            }
            case "card_sale":
            {
                var card = await cardRepo.GetByIdAsync(settlement.BizId, ct);
                if (card?.SoldBy is not long soldBy || card.Template is null) break;
                var baseAmount = Math.Round(settlement.Amount, 2);
                if (baseAmount <= 0) break;
                if (card.Template.SalesCommission > 0)
                    candidates.Add(new("card_sale", card.Id, card.CardNo, 0, soldBy,
                        CommissionType.CardSale, baseAmount, card.Template.SalesCommission,
                        $"卡模板销售提成（{card.Template.Name}）"));
                else
                    candidates.Add(new("card_sale", card.Id, card.CardNo, 0, soldBy,
                        CommissionType.CardSale, baseAmount));
                break;
            }
            default:
                return 0;
        }
        if (candidates.Count == 0) return 0;

        var settleDate = DateOnly.FromDateTime(DateTime.Now);
        var rules = await commissionRepo.ListActiveRulesAsync(settleDate, ct);
        var users = await UserNameMapAsync(ct);
        var roleCache = new Dictionary<long, List<string>>();
        var seen = new HashSet<string>();
        var created = 0;

        foreach (var c in candidates)
        {
            if (!roleCache.TryGetValue(c.UserId, out var roles))
            {
                roles = await approvalRepo.GetUserRoleCodesAsync(c.UserId, ct);
                roleCache[c.UserId] = roles;
            }
            decimal amount;
            long? ruleId;
            string ruleName;
            string calcMode;
            decimal rate;
            if (c.FixedAmount is > 0 and decimal fixedAmount)
            {
                ruleId = null;
                ruleName = c.FixedRuleName ?? "固定提成";
                calcMode = CommissionCalcMode.Fixed;
                rate = fixedAmount;
                amount = Math.Round(fixedAmount, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                var rule = ResolveRule(rules, c.CommissionType, c.UserId, roles);
                if (rule is null) continue;
                ruleId = rule.Id;
                ruleName = rule.RuleName;
                calcMode = rule.CalcMode;
                rate = rule.Rate;
                amount = rule.CalcMode == CommissionCalcMode.Fixed
                    ? Math.Round(rule.Rate, 2, MidpointRounding.AwayFromZero)
                    : Math.Round(c.BaseAmount * rule.Rate / 100m, 2, MidpointRounding.AwayFromZero);
            }
            if (amount <= 0) continue;
            var key = $"{c.SourceType}|{c.SourceItemId}|{c.UserId}|{c.CommissionType}";
            if (!seen.Add(key)) continue;

            await commissionRepo.AddRecordAsync(new CommissionRecord
            {
                SourceType = c.SourceType, SourceId = c.SourceId, SourceNo = c.SourceNo,
                SourceItemId = c.SourceItemId, SettlementId = settlement.Id, SettlementNo = settlement.SettleNo,
                UserId = c.UserId, UserName = users.GetValueOrDefault(c.UserId, $"#{c.UserId}"),
                RoleCode = null,
                CommissionType = c.CommissionType, RuleId = ruleId, RuleName = ruleName,
                BaseAmount = Math.Round(c.BaseAmount, 2), CalcMode = calcMode, Rate = rate,
                CommissionAmount = amount, Status = CommissionStatus.Pending, SettleDate = settleDate,
            }, ct);
            created++;
        }
        if (created > 0) await uow.SaveChangesAsync(ct);
        return created;
    }

    private static CommissionRule? ResolveRule(List<CommissionRule> rules, string commissionType,
        long userId, List<string> roles)
    {
        return rules
            .Where(r => r.CommissionType == commissionType
                && (r.TargetUserId is null || r.TargetUserId == userId)
                && (string.IsNullOrEmpty(r.TargetRole) || roles.Contains(r.TargetRole)))
            .OrderByDescending(r => r.TargetUserId is not null ? 3 : string.IsNullOrEmpty(r.TargetRole) ? 1 : 2)
            .ThenByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Id)
            .FirstOrDefault();
    }

    /// 冲回指定结算单的未冲回提成记录（不保存，由调用方统一保存）
    public async Task<int> ReverseForSettlementAsync(long settlementId, string reason, long operatorId,
        CancellationToken ct = default)
    {
        var records = await commissionRepo.ListBySettlementAsync(settlementId, ct);
        return ReverseRecords(records, reason, operatorId);
    }

    /// 冲回指定业务单据的未冲回提成记录（工单作废等，不保存，由调用方保存）
    public async Task<int> ReverseForSourceAsync(string sourceType, long sourceId, string reason,
        long operatorId, CancellationToken ct = default)
    {
        var records = await commissionRepo.ListBySourceAsync(sourceType, sourceId, ct);
        return ReverseRecords(records, reason, operatorId);
    }

    private static int ReverseRecords(List<CommissionRecord> records, string reason, long operatorId)
    {
        var now = DateTime.Now;
        var updated = 0;
        foreach (var r in records)
        {
            var text = r.Status == CommissionStatus.Paid
                ? $"{reason}（已发放，需从下期工资扣回）"
                : reason;
            if (r.MarkReversed(now, operatorId, text)) updated++;
        }
        return updated;
    }

    // ===== 查询 =====

    public async Task<PagedResult<CommissionRecordDto>> ListRecordsAsync(DateOnly? from, DateOnly? to,
        long? userId, string? status, string? sourceType, string? commissionType, string? keyword,
        int page, int size, CancellationToken ct = default)
    {
        var res = await commissionRepo.ListRecordsAsync(from, to, userId, status, sourceType,
            commissionType, keyword, page, size, ct);
        return new PagedResult<CommissionRecordDto>(res.Total, res.Rows.Select(ToRecordDto).ToList());
    }

    public async Task<List<CommissionSummaryDto>> SummaryAsync(DateOnly? from, DateOnly? to, long? userId,
        string? commissionType, string? sourceType, string? keyword, CancellationToken ct = default)
    {
        var rows = await commissionRepo.SummaryAsync(from, to, userId, commissionType, sourceType, keyword, ct);
        return rows.Select(r => new CommissionSummaryDto(r.UserId, r.UserName, r.RecordCount, r.BaseTotal,
            r.PendingAmount, r.ConfirmedAmount, r.PaidAmount, r.ReversedAmount,
            r.PendingAmount + r.ConfirmedAmount + r.PaidAmount)).ToList();
    }

    // ===== 确认 / 发放 =====

    public async Task<CommissionBatchResultDto> ConfirmAsync(List<long>? ids, CancellationToken ct = default)
    {
        var distinct = (ids ?? new()).Where(i => i > 0).Distinct().ToList();
        if (distinct.Count == 0) throw new DomainException("请选择提成记录");
        var records = await commissionRepo.ListByIdsAsync(distinct, ct);
        if (records.Count != distinct.Count)
            throw new DomainException("部分提成记录不存在或不属于当前门店");
        var invalid = records.FirstOrDefault(r => r.Status != CommissionStatus.Pending);
        if (invalid is not null)
            throw new DomainException($"提成记录 #{invalid.Id} 当前状态为{StatusLabel(invalid.Status)}，仅待确认记录可以确认");
        var operatorId = OperatorId;
        var now = DateTime.Now;
        foreach (var r in records) r.Confirm(now, operatorId);
        await uow.SaveChangesAsync(ct);
        return new CommissionBatchResultDto(records.Count, records.Sum(r => r.CommissionAmount),
            records.Select(r => r.Id).ToList());
    }

    public async Task<CommissionBatchResultDto> PayAsync(List<long>? ids, CancellationToken ct = default)
    {
        var distinct = (ids ?? new()).Where(i => i > 0).Distinct().ToList();
        if (distinct.Count == 0) throw new DomainException("请选择提成记录");
        var records = await commissionRepo.ListByIdsAsync(distinct, ct);
        if (records.Count != distinct.Count)
            throw new DomainException("部分提成记录不存在或不属于当前门店");
        var invalid = records.FirstOrDefault(r => r.Status != CommissionStatus.Confirmed);
        if (invalid is not null)
            throw new DomainException($"提成记录 #{invalid.Id} 当前状态为{StatusLabel(invalid.Status)}，请先确认后再发放");
        var operatorId = OperatorId;
        var now = DateTime.Now;
        foreach (var r in records) r.MarkPaid(now, operatorId);
        await uow.SaveChangesAsync(ct);
        return new CommissionBatchResultDto(records.Count, records.Sum(r => r.CommissionAmount),
            records.Select(r => r.Id).ToList());
    }

    // ===== 提成规则 =====

    public async Task<List<CommissionRuleDto>> ListRulesAsync(bool includeInactive, string? commissionType,
        CancellationToken ct = default)
    {
        var rules = await commissionRepo.ListRulesAsync(includeInactive, commissionType, ct);
        var users = await UserNameMapAsync(ct);
        return rules.Select(r => ToRuleDto(r, users)).ToList();
    }

    public async Task<CommissionRuleDto> CreateRuleAsync(SaveCommissionRuleInput input,
        CancellationToken ct = default)
    {
        var normalized = await NormalizeAndValidateAsync(input, ct);
        var rule = new CommissionRule
        {
            RuleName = input.RuleName.Trim(),
            CommissionType = input.CommissionType.Trim().ToLowerInvariant(),
            TargetRole = normalized.TargetRole,
            TargetUserId = normalized.TargetUserId,
            CalcMode = input.CalcMode.Trim().ToLowerInvariant(),
            Rate = input.Rate,
            EffectiveFrom = normalized.EffectiveFrom,
            IsActive = input.IsActive,
            Remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim(),
        };
        await commissionRepo.AddRuleAsync(rule, ct);
        await uow.SaveChangesAsync(ct);
        var users = await UserNameMapAsync(ct);
        return ToRuleDto(rule, users);
    }

    public async Task<CommissionRuleDto> UpdateRuleAsync(long id, SaveCommissionRuleInput input,
        CancellationToken ct = default)
    {
        var rule = await commissionRepo.GetRuleAsync(id, ct)
            ?? throw new DomainException($"提成规则 {id} 不存在");
        var normalized = await NormalizeAndValidateAsync(input, ct);
        ApplyRuleFields(rule, input, normalized);
        await uow.SaveChangesAsync(ct);
        var users = await UserNameMapAsync(ct);
        return ToRuleDto(rule, users);
    }

    public async Task DisableRuleAsync(long id, CancellationToken ct = default)
    {
        var rule = await commissionRepo.GetRuleAsync(id, ct)
            ?? throw new DomainException($"提成规则 {id} 不存在");
        rule.IsActive = false;
        await uow.SaveChangesAsync(ct);
    }

    public async Task<RuleRequestResultDto> SubmitRuleRequestAsync(CommissionRuleRequestInput input,
        CancellationToken ct = default)
    {
        var action = (input.Action ?? "").Trim().ToLowerInvariant();
        if (action is not ("create" or "update"))
            throw new DomainException("申请类型仅支持 create/update");
        if (string.IsNullOrWhiteSpace(input.Reason)) throw new DomainException("申请原因必填");
        if (input.Rule is null) throw new DomainException("规则内容必填");

        long bizId = 0;
        string actionText;
        if (action == "update")
        {
            if (input.RuleId is null or <= 0) throw new DomainException("修改申请必须指定规则");
            var rule = await commissionRepo.GetRuleAsync(input.RuleId.Value, ct)
                ?? throw new DomainException($"提成规则 {input.RuleId} 不存在");
            if (await approvalRepo.HasPendingAsync("commission_rule", rule.Id, ct))
                throw new DomainException("该提成规则已有待审批的变更申请");
            bizId = rule.Id;
            actionText = $"修改规则 #{rule.Id}";
        }
        else
        {
            actionText = "新建规则";
        }

        var normalized = await NormalizeAndValidateAsync(input.Rule, ct);
        var snapshot = new RuleSnapshot(action, input.RuleId ?? 0, input.Rule.RuleName.Trim(),
            input.Rule.CommissionType.Trim().ToLowerInvariant(), normalized.TargetRole,
            normalized.TargetUserId, input.Rule.CalcMode.Trim().ToLowerInvariant(), input.Rule.Rate,
            normalized.EffectiveFrom.ToString("yyyy-MM-dd"), input.Rule.IsActive,
            string.IsNullOrWhiteSpace(input.Rule.Remark) ? null : input.Rule.Remark.Trim());
        var unit = snapshot.CalcMode == CommissionCalcMode.Fixed
            ? $"固定 {snapshot.Rate} 元/条"
            : $"{snapshot.Rate}%";
        var summary = $"{actionText}：{snapshot.RuleName}（{TypeLabel(snapshot.CommissionType)}，{unit}）";
        var log = ApprovalLog.Submit("commission_rule", bizId, snapshot.RuleName, summary,
            input.Reason.Trim(), null, new[] { "manager" },
            JsonSerializer.Serialize(snapshot, JsonOpts), OperatorId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return new RuleRequestResultDto(log.Id, summary, WorkOrder.Db(log.Status));
    }

    /// 审批终审执行：按快照落规则（不保存，由审批流程统一保存）
    public async Task ApplyApprovedRuleAsync(ApprovalLog log, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(log.SnapshotJson))
            throw new DomainException("审批单缺少规则快照");
        var snapshot = JsonSerializer.Deserialize<RuleSnapshot>(log.SnapshotJson, JsonOpts)
            ?? throw new DomainException("审批单规则快照解析失败");
        var input = new SaveCommissionRuleInput(snapshot.RuleName, snapshot.CommissionType,
            snapshot.TargetRole, snapshot.TargetUserId, snapshot.CalcMode, snapshot.Rate,
            DateOnly.TryParse(snapshot.EffectiveFrom, out var eff) ? eff : null,
            snapshot.IsActive, snapshot.Remark);
        var normalized = await NormalizeAndValidateAsync(input, ct);
        if (snapshot.Action == "create")
        {
            await commissionRepo.AddRuleAsync(new CommissionRule
            {
                RuleName = input.RuleName.Trim(),
                CommissionType = input.CommissionType.Trim().ToLowerInvariant(),
                TargetRole = normalized.TargetRole,
                TargetUserId = normalized.TargetUserId,
                CalcMode = input.CalcMode.Trim().ToLowerInvariant(),
                Rate = input.Rate,
                EffectiveFrom = normalized.EffectiveFrom,
                IsActive = input.IsActive,
                Remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim(),
            }, ct);
        }
        else
        {
            var rule = await commissionRepo.GetRuleAsync(snapshot.RuleId, ct)
                ?? throw new DomainException($"提成规则 {snapshot.RuleId} 不存在");
            ApplyRuleFields(rule, input, normalized);
        }
    }

    private static void ApplyRuleFields(CommissionRule rule, SaveCommissionRuleInput input,
        (string? TargetRole, long? TargetUserId, DateOnly EffectiveFrom) normalized)
    {
        rule.RuleName = input.RuleName.Trim();
        rule.CommissionType = input.CommissionType.Trim().ToLowerInvariant();
        rule.TargetRole = normalized.TargetRole;
        rule.TargetUserId = normalized.TargetUserId;
        rule.CalcMode = input.CalcMode.Trim().ToLowerInvariant();
        rule.Rate = input.Rate;
        rule.EffectiveFrom = normalized.EffectiveFrom;
        rule.IsActive = input.IsActive;
        rule.Remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
    }

    private async Task<(string? TargetRole, long? TargetUserId, DateOnly EffectiveFrom)>
        NormalizeAndValidateAsync(SaveCommissionRuleInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.RuleName)) throw new DomainException("规则名称必填");
        if (input.RuleName.Trim().Length > 64) throw new DomainException("规则名称不能超过 64 字");
        var type = (input.CommissionType ?? "").Trim().ToLowerInvariant();
        if (!CommissionType.All.Contains(type))
            throw new DomainException("提成类型仅支持 wo_labor/wo_part/wo_revenue/sales/card_sale");
        var calcMode = (input.CalcMode ?? "").Trim().ToLowerInvariant();
        if (calcMode is not (CommissionCalcMode.Percent or CommissionCalcMode.Fixed))
            throw new DomainException("计算方式仅支持 percent/fixed");
        if (input.Rate <= 0) throw new DomainException("提成比例/金额必须大于 0");
        if (calcMode == CommissionCalcMode.Percent && input.Rate > 100)
            throw new DomainException("提成比例不能超过 100%");
        if (calcMode == CommissionCalcMode.Fixed && input.Rate > 100000)
            throw new DomainException("固定提成金额过大");

        var role = string.IsNullOrWhiteSpace(input.TargetRole)
            ? null
            : input.TargetRole.Trim().ToLowerInvariant();
        if (role is not null && !ValidRoles.Contains(role))
            throw new DomainException($"未知适用角色：{input.TargetRole}");
        long? targetUserId = input.TargetUserId is > 0 ? input.TargetUserId : null;
        if (role is not null && targetUserId is not null)
            throw new DomainException("适用对象只能是全员、指定角色、指定员工三者之一");
        if (targetUserId is long uid)
        {
            var users = await UserNameMapAsync(ct);
            if (!users.ContainsKey(uid))
                throw new DomainException($"员工 #{uid} 不存在或已停用");
        }
        var effectiveFrom = input.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.Today);
        return (role, targetUserId, effectiveFrom);
    }

    private async Task<Dictionary<long, string>> UserNameMapAsync(CancellationToken ct) =>
        (await searchRepo.ListUsersAsync(null, ct))
        .GroupBy(u => u.Id)
        .ToDictionary(g => g.Key, g => g.First().RealName);

    private static CommissionRuleDto ToRuleDto(CommissionRule r, Dictionary<long, string> users) => new(
        r.Id, r.RuleName, r.CommissionType, r.TargetRole, r.TargetUserId,
        r.TargetUserId is long uid ? users.GetValueOrDefault(uid, $"#{uid}") : null,
        r.CalcMode, r.Rate, r.EffectiveFrom, r.IsActive, r.Remark, r.CreatedAt, r.UpdatedAt);

    private static CommissionRecordDto ToRecordDto(CommissionRecord r) => new(
        r.Id, r.SettlementId, r.SettlementNo, r.SourceType, r.SourceId, r.SourceNo, r.SourceItemId,
        r.UserId, r.UserName, r.RoleCode, r.CommissionType, r.RuleId, r.RuleName, r.BaseAmount,
        r.CalcMode, r.Rate, r.CommissionAmount, r.Status, r.SettleDate, r.ConfirmedAt, r.ConfirmedBy,
        r.PaidAt, r.PaidBy, r.ReversedAt, r.ReversedBy, r.ReverseReason, r.Remark, r.CreatedAt);
}
