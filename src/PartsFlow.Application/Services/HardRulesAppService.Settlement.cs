using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record SettlementTaxLineDto(long Id, long SettlementId, string TaxCategory, string TaxName,
    decimal TaxRate, decimal AmountExclTax, decimal TaxAmount, decimal TotalAmount);

public record DailyCloseInput(DateOnly CloseDate, string ShiftName, decimal CashCounted,
    string? DiffReason, string SignerName, string? SignatureData);

public record DailyClosePreviewDto(DateOnly CloseDate, string ShiftName, List<PaySummaryRow> Summary,
    decimal ReceivableTotal, decimal CashExpected, bool AlreadyClosed);

public record DailyCloseDto(long Id, string CloseNo, DateOnly CloseDate, string ShiftName, long CashierId,
    List<PaySummaryRow> Summary, decimal ReceivableTotal, decimal CashExpected, decimal CashCounted,
    decimal CashDiff, string? DiffReason, string? SignerName, string? SignatureData, string Status,
    DateTime CreatedAt);

public record RedflushInput(string Reason, long OperatorId, long? ApprovalId = null);

public record RedflushDto(long Id, string RedNo, long SettlementId, string Reason, decimal Amount,
    long OperatorId, long? ApproverId, long? ApprovalId, DateTime CreatedAt);

public partial class HardRulesAppService
{
    public async Task<List<SettlementTaxLineDto>> CreateTaxLinesAsync(long settlementId, decimal totalAmount,
        WorkOrder? wo, SalesOrder? so, CancellationToken ct = default)
    {
        decimal serviceBase = 0m, goodsBase = 0m;
        if (wo is not null)
        {
            serviceBase = wo.LaborAmount + wo.AuxAmount + wo.ManageAmount + wo.OtherAmount;
            goodsBase = wo.PartsAmount;
            var scale = wo.GrossAmount > 0 ? totalAmount / wo.GrossAmount : 0m;
            serviceBase = Math.Round(serviceBase * scale, 2);
            goodsBase = Math.Round(goodsBase * scale, 2);
        }
        else if (so is not null)
        {
            goodsBase = totalAmount;
        }
        else
        {
            goodsBase = totalAmount;
        }

        var diff = Math.Round(totalAmount - serviceBase - goodsBase, 2);
        if (diff != 0)
        {
            if (goodsBase > 0 || serviceBase == 0) goodsBase += diff;
            else serviceBase += diff;
        }

        var result = new List<SettlementTaxLineDto>();
        async Task AddLine(string category, string name, decimal rate, decimal total)
        {
            if (total == 0) return;
            var excl = Math.Round(total / (1m + rate / 100m), 2, MidpointRounding.AwayFromZero);
            var tax = Math.Round(total - excl, 2);
            var line = new SettlementTaxLine
            {
                SettlementId = settlementId, TaxCategory = category, TaxName = name, TaxRate = rate,
                AmountExclTax = excl, TaxAmount = tax, TotalAmount = total,
            };
            await hr.AddTaxLineAsync(line, ct);
            result.Add(new SettlementTaxLineDto(0, settlementId, category, name, rate, excl, tax, total));
        }
        await AddLine("service", "服务(6%)", 6m, serviceBase);
        await AddLine("goods", "货物(13%)", 13m, goodsBase);
        await uow.SaveChangesAsync(ct);
        var saved = await hr.ListTaxLinesAsync(settlementId, ct);
        return saved.Select(ToTaxDto).ToList();
    }

    public async Task<List<SettlementTaxLineDto>> GetTaxLinesAsync(long settlementId, CancellationToken ct = default) =>
        (await hr.ListTaxLinesAsync(settlementId, ct)).Select(ToTaxDto).ToList();

    private static SettlementTaxLineDto ToTaxDto(SettlementTaxLine t) => new(
        t.Id, t.SettlementId, t.TaxCategory, t.TaxName, t.TaxRate, t.AmountExclTax, t.TaxAmount, t.TotalAmount);

    public async Task<DailyClosePreviewDto> PreviewDailyCloseAsync(DateOnly date, string shift,
        CancellationToken ct = default)
    {
        var summary = await hr.GetPaySummaryAsync(date, ct);
        var total = summary.Sum(s => s.Amount);
        var cashExpected = summary.Where(s => s.PayMethod == "cash").Sum(s => s.Amount);
        var existing = await hr.FindDailyCloseAsync(date, shift, ct);
        return new DailyClosePreviewDto(date, shift, summary, total, cashExpected, existing is not null);
    }

    public async Task<DailyCloseDto> CreateDailyCloseAsync(DailyCloseInput input, CancellationToken ct = default)
    {
        var shift = string.IsNullOrWhiteSpace(input.ShiftName) ? "白班" : input.ShiftName.Trim();
        if (string.IsNullOrWhiteSpace(input.SignerName)) throw new DomainException("交班签字人必填");
        if (string.IsNullOrWhiteSpace(input.SignatureData)) throw new DomainException("交班签字数据必填");
        if (await hr.FindDailyCloseAsync(input.CloseDate, shift, ct) is not null)
            throw new DomainException($"{input.CloseDate:yyyy-MM-dd} {shift} 已完成日结，不能重复日结");

        var summary = await hr.GetPaySummaryAsync(input.CloseDate, ct);
        var receivable = summary.Sum(s => s.Amount);
        var cashExpected = summary.Where(s => s.PayMethod == "cash").Sum(s => s.Amount);
        var cashCounted = input.CashCounted;
        var cashDiff = Math.Round(cashCounted - cashExpected, 2);
        if (cashDiff != 0 && string.IsNullOrWhiteSpace(input.DiffReason))
            throw new DomainException($"现金盘点不平（应有 {cashExpected}，实盘 {cashCounted}，差异 {cashDiff}），必须填写差异说明");

        var prefix = "DC" + input.CloseDate.ToString("yyyyMMdd");
        var closeNo = await hr.NextNoAsync("daily_close", "close_no", prefix, 3, ct);
        var close = new DailyClose
        {
            CloseNo = closeNo, CloseDate = input.CloseDate, ShiftName = shift,
            CashierId = store.UserId ?? 0, SummaryJson = Json(summary),
            ReceivableTotal = receivable, CashExpected = cashExpected, CashCounted = cashCounted,
            CashDiff = cashDiff, DiffReason = string.IsNullOrWhiteSpace(input.DiffReason) ? null : input.DiffReason.Trim(),
            SignerName = input.SignerName.Trim(), SignatureData = input.SignatureData, Status = "closed",
        };
        await hr.AddDailyCloseAsync(close, ct);
        await uow.SaveChangesAsync(ct);
        return ToDailyCloseDto(close);
    }

    public async Task<List<DailyCloseDto>> ListDailyClosesAsync(CancellationToken ct = default) =>
        (await hr.ListDailyClosesAsync(ct)).Select(ToDailyCloseDto).ToList();

    private static DailyCloseDto ToDailyCloseDto(DailyClose c)
    {
        List<PaySummaryRow> summary;
        try
        {
            summary = JsonSerializer.Deserialize<List<PaySummaryRow>>(c.SummaryJson, JsonOpts) ?? new();
        }
        catch (JsonException)
        {
            summary = new();
        }
        return new DailyCloseDto(c.Id, c.CloseNo, c.CloseDate, c.ShiftName, c.CashierId, summary,
            c.ReceivableTotal, c.CashExpected, c.CashCounted, c.CashDiff, c.DiffReason,
            c.SignerName, c.SignatureData, c.Status, c.CreatedAt);
    }

    public Task<long?> GetRedflushedSettlementIdAsync(string bizType, long bizId,
        CancellationToken ct = default) => hr.GetRedflushedSettlementIdAsync(bizType, bizId, ct);

    public async Task<List<RedflushDto>> ListRedflushAsync(long? settlementId = null,
        CancellationToken ct = default) =>
        (await hr.ListRedflushAsync(settlementId, ct))
        .Select(r => new RedflushDto(r.Id, r.RedNo, r.SettlementId, r.Reason, r.Amount, r.OperatorId,
            r.ApproverId, r.ApprovalId, r.CreatedAt)).ToList();

    public async Task<RedflushDto> RedflushAsync(long settlementId, string reason, long operatorId,
        long? approvalId = null, long? approverId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("红冲原因必填");
        var settlement = await hr.GetSettlementTrackedAsync(settlementId, ct)
            ?? throw new DomainException($"结算单 {settlementId} 不存在");
        if (settlement.RedFlushedAt is not null) throw new DomainException("结算单已红冲，不能重复红冲");

        var fromApproval = approverId is not null;
        if (fromApproval)
        {
            // 审批终审执行路径：审批单状态此时仍为待审批，由调用方完成审批留痕
            approvalId ??= null;
        }
        else if (approvalId is long aid)
        {
            var log = await approvalRepo.GetAsync(aid, ct) ?? throw new DomainException($"审批单 {aid} 不存在");
            if (log.BizType != "void_redflush" || log.BizId != settlementId)
                throw new DomainException("审批单与当前结算单不匹配");
            if (log.Status != Domain.Approvals.ApprovalStatus.Approved)
                throw new DomainException("作废红冲审批单尚未通过");
            log.MarkConsumed(DateTime.Now);
        }
        else
        {
            var roles = await approvalRepo.GetUserRoleCodesAsync(operatorId, ct);
            if (!roles.Contains("manager"))
                throw new DomainException("红冲结算单需店长操作或持已通过的作废红冲审批单");
        }

        var now = DateTime.Now;
        var snapshot = Json(new
        {
            settlement.Id, settlement.SettleNo, settlement.BizType, settlement.BizId, settlement.CustomerId,
            settlement.Amount, settlement.DeductibleAmount, status = WorkOrder.Db(settlement.Status),
            payments = settlement.Payments.Select(p => new
            {
                payMethod = WorkOrder.Db(p.PayMethod), p.Amount, p.MemberCardId, p.CardTxnId, p.PaidAt,
            }).ToList(),
        });

        settlement.MarkRedFlushed(now, operatorId);

        if (settlement.BizType == "work_order")
        {
            var wo = await hr.GetWorkOrderTrackedAsync(settlement.BizId, ct);
            if (wo is not null && wo.Status == WorkOrderStatus.Settled)
                wo.ReopenForResettlement(operatorId, $"结算单 {settlement.SettleNo} 红冲重开：{reason}");
        }
        else if (settlement.BizType == "sales_order")
        {
            var so = await soRepo.GetWithItemsAsync(settlement.BizId, ct);
            if (so is not null && so.Status == SalesOrderStatus.Settled)
                so.ReopenForResettlement(0);
        }

        await commissionSvc.ReverseForSettlementAsync(settlementId,
            $"结算单 {settlement.SettleNo} 红冲：{reason.Trim()}", operatorId, ct);

        var redNo = await hr.NextNoAsync("settlement_redflush", "red_no", "RF" + now.ToString("yyyyMMdd"), 3, ct);
        var red = new SettlementRedflush
        {
            RedNo = redNo, SettlementId = settlementId, Reason = reason.Trim(), Amount = settlement.Amount,
            OperatorId = operatorId, ApproverId = approverId, ApprovalId = approvalId, SnapshotJson = snapshot,
        };
        await hr.AddRedflushAsync(red, ct);
        await uow.SaveChangesAsync(ct);
        return new RedflushDto(red.Id, red.RedNo, red.SettlementId, red.Reason, red.Amount, red.OperatorId,
            red.ApproverId, red.ApprovalId, red.CreatedAt);
    }
}
