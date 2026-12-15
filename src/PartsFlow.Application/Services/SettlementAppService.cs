using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.MemberCards;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;
using static PartsFlow.Application.Services.QuotationAppService;

namespace PartsFlow.Application.Services;

public record PayInput(string Method, decimal Amount, long CashierId,
    string? CardNo = null, long? ServiceItemId = null, bool ForceConfirm = false);

public record SettlementDto(long Id, string SettleNo, string BizType, long BizId, long CustomerId,
    decimal Amount, decimal DeductibleAmount, decimal PaidAmount, decimal CreditAmount, string Status,
    List<SettlementPaymentDto> Payments, List<SettlementTaxLineDto> TaxLines,
    DateTime? RedFlushedAt = null, long? RedFlushOfId = null);

public record SettlementPaymentDto(string PayMethod, decimal Amount, long? MemberCardId, long? CardTxnId, DateTime PaidAt);

public class SettlementAppService(
    ISettlementRepository settleRepo, IWorkOrderRepository woRepo,
    IMemberCardRepository cardRepo, ICustomerRepository custRepo,
    ISalesOrderRepository soRepo, IApprovalRepository approvalRepo, IUnitOfWork uow,
    HardRulesAppService hard, CommissionAppService commissionSvc)
{
    public async Task<SettlementDto> CreateFromWorkOrderAsync(long woId, long operatorId,
        decimal deductibleAmount = 0m, CancellationToken ct = default)
    {
        var wo = await woRepo.GetWithItemsAsync(woId, ct)
            ?? throw new DomainException($"工单 {woId} 不存在");
        if (wo.Status != WorkOrderStatus.Settling)
            throw new DomainException($"工单状态 {WorkOrder.Db(wo.Status)} 不能生成结算单（需 settling）");
        if (await settleRepo.GetByBizAsync("work_order", woId, ct) is not null)
            throw new DomainException("该工单已生成结算单");

        // 理赔直赔：结算对象记保险公司，车主只付免赔额；误差率>3% 必须已登记承担方
        var customerId = wo.CustomerId;
        var deductible = 0m;
        if (wo.WoType == WorkOrderType.Insurance)
        {
            var insurerId = wo.InsurerId
                ?? throw new DomainException("理赔工单未登记保险公司，不能生成结算单");
            wo.CheckLossVariance();
            if (deductibleAmount < 0 || deductibleAmount > wo.TotalAmount)
                throw new DomainException("免赔额必须在 0 与应收总额之间");
            var insurer = await custRepo.GetByIdAsync(insurerId, ct)
                ?? throw new DomainException($"保险公司 #{insurerId} 不存在");
            if (insurer.CustType != CustomerType.Insurer)
                throw new DomainException($"{insurer.Name} 不是保险公司客户");
            customerId = insurerId;
            deductible = deductibleAmount;
        }

        var settleNo = await settleRepo.NextSettleNoAsync(ct);
        var settlement = Settlement.Create(settleNo, "work_order", woId, customerId, wo.TotalAmount, deductible);
        settlement.RedFlushOfId = await hard.GetRedflushedSettlementIdAsync("work_order", woId, ct);
        await settleRepo.AddAsync(settlement, ct);
        await uow.SaveChangesAsync(ct);
        await hard.CreateTaxLinesAsync(settlement.Id, settlement.Amount, wo, null, ct);

        wo.SettlementId = settlement.Id;
        await uow.SaveChangesAsync(ct);
        return await ToDtoAsync(settlement, ct);
    }

    public async Task<SettlementDto> CreateFromSalesOrderAsync(long soId, long operatorId,
        CancellationToken ct = default)
    {
        var so = await soRepo.GetWithItemsAsync(soId, ct)
            ?? throw new DomainException($"销售单 {soId} 不存在");
        if (so.Status != SalesOrderStatus.Shipped)
            throw new DomainException($"销售单状态 {WorkOrder.Db(so.Status)} 不能生成结算单（需已出库）");
        if (await settleRepo.GetByBizAsync("sales_order", soId, ct) is not null)
            throw new DomainException("该销售单已生成结算单");

        var settleNo = await settleRepo.NextSettleNoAsync(ct);
        var settlement = Settlement.Create(settleNo, "sales_order", so.Id, so.CustomerId, so.TotalAmount);
        settlement.RedFlushOfId = await hard.GetRedflushedSettlementIdAsync("sales_order", so.Id, ct);
        await settleRepo.AddAsync(settlement, ct);
        await uow.SaveChangesAsync(ct);
        await hard.CreateTaxLinesAsync(settlement.Id, settlement.Amount, null, so, ct);

        so.SettlementId = settlement.Id;
        await uow.SaveChangesAsync(ct);
        return await ToDtoAsync(settlement, ct);
    }

    public async Task<SettlementDto?> GetAsync(long id, CancellationToken ct = default) =>
        await ToDtoAsync(await LoadAsync(id, ct), ct);

    public async Task<SettlementDto> PayAsync(long id, PayInput input, CancellationToken ct = default)
    {
        var settlement = await LoadAsync(id, ct);
        if (!Enum.TryParse<PayMethod>(Normalize(input.Method), out var method))
            throw new DomainException($"未知支付方式：{input.Method}");
        if (method == PayMethod.Credit)
            throw new DomainException("挂账请走单独的挂账接口");

        long? cardId = null, txnId = null;
        if (method is PayMethod.CardBalance or PayMethod.CardTimes or PayMethod.CardPackage)
        {
            if (string.IsNullOrWhiteSpace(input.CardNo))
                throw new DomainException("卡支付必须传入卡号");
            var card = await cardRepo.GetByCardNoAsync(input.CardNo, ct)
                ?? throw new DomainException($"卡 {input.CardNo} 不存在");
            if (card.CustomerId != settlement.CustomerId)
                throw new DomainException("该卡不属于本结算单客户");
            var template = card.Template ?? throw new DomainException("卡模板未配置");

            if (!input.ForceConfirm && await cardRepo.HasConsumeWithinAsync(card.Id, TimeSpan.FromMinutes(5), ct))
                throw new DomainException("5分钟内已核销过本卡，疑似重复操作；确认无误请携带 forceConfirm=true 重试");

            var now = DateTime.Now;
            CardTxn txn;
            if (method == PayMethod.CardBalance)
            {
                if (template.CardType != CardType.Stored)
                    throw new DomainException("余额支付仅支持储值卡");
                if (settlement.PaidAmount + input.Amount > settlement.Amount)
                    throw new DomainException($"实收合计不能超过应收（{settlement.Amount}元）");
                txn = card.RedeemStored(input.Amount, input.CashierId, now,
                    bizType: "settlement", bizId: settlement.Id);
            }
            else
            {
                if (template.CardType is not (CardType.Times or CardType.Package))
                    throw new DomainException("次卡/套餐支付仅支持次卡或套餐卡");
                if (input.ServiceItemId is null)
                    throw new DomainException("次卡/套餐支付必须指定服务项目");
                var todayCount = await cardRepo.CountTodayConsumesAsync(card.Id, ct);
                txn = card.RedeemTimes(template, input.ServiceItemId.Value, todayCount,
                    input.CashierId, now, bizType: "settlement", bizId: settlement.Id);
            }
            cardId = card.Id;
            // 先落卡流水拿到 Id，再关联到支付记录
            await uow.SaveChangesAsync(ct);
            txnId = txn.Id;
        }

        var payment = settlement.AddPayment(method, input.Amount, input.CashierId, cardId, txnId);
        await uow.SaveChangesAsync(ct);
        await SettleWorkOrderIfPaidAsync(settlement, input.CashierId, ct);
        await SettleSalesOrderIfPaidAsync(settlement, ct);
        await commissionSvc.GenerateForSettlementAsync(settlement, ct);
        return await ToDtoAsync(settlement, ct);
    }

    public async Task<SettlementDto> CreditAsync(long id, long cashierId, long? approvalId = null,
        CancellationToken ct = default)
    {
        var settlement = await LoadAsync(id, ct);
        var customer = await custRepo.GetByIdAsync(settlement.CustomerId, ct)
            ?? throw new DomainException("结算单客户不存在");
        // 保司直赔：应收记入保司（v_customer_ar），不受客户信用额度约束
        if (customer.CustType != CustomerType.Insurer)
        {
            if (customer.CreditLimit <= 0)
                throw new DomainException("客户未配置信用额度，不允许挂账");
            var openAr = await settleRepo.GetCustomerOpenCreditAsync(settlement.CustomerId, ct);
            if (openAr + settlement.CreditAmount > customer.CreditLimit)
            {
                // 超额度挂账必须持店长审批单，挂账动作消费审批
                if (approvalId is null)
                    throw new DomainException(
                        $"超出信用额度（额度{customer.CreditLimit}，已挂账{openAr}，本单{settlement.CreditAmount}），需店长审批");
                var log = await approvalRepo.GetAsync(approvalId.Value, ct)
                    ?? throw new DomainException($"审批单 {approvalId} 不存在");
                if (log.BizType != "credit" || log.BizId != settlement.Id)
                    throw new DomainException("审批单与当前结算单不匹配");
                log.MarkConsumed(DateTime.Now);
            }
        }

        settlement.MarkCredit(cashierId);
        await uow.SaveChangesAsync(ct);
        await SettleWorkOrderIfPaidAsync(settlement, cashierId, ct);
        await SettleSalesOrderIfPaidAsync(settlement, ct);
        await commissionSvc.GenerateForSettlementAsync(settlement, ct);
        return await ToDtoAsync(settlement, ct);
    }

    private async Task SettleWorkOrderIfPaidAsync(Settlement settlement, long operatorId, CancellationToken ct)
    {
        if (settlement.BizType != "work_order") return;
        if (settlement.Status is not (SettlementStatus.Paid or SettlementStatus.Credit)) return;
        var wo = await woRepo.GetWithItemsAsync(settlement.BizId, ct);
        if (wo is null || wo.Status != WorkOrderStatus.Settling) return;
        wo.TransitionTo(WorkOrderStatus.Settled, "settle", operatorId, $"结算单 {settlement.SettleNo}");
        await uow.SaveChangesAsync(ct);
    }

    private async Task SettleSalesOrderIfPaidAsync(Settlement settlement, CancellationToken ct)
    {
        if (settlement.BizType != "sales_order") return;
        if (settlement.Status is not (SettlementStatus.Paid or SettlementStatus.Credit)) return;
        var so = await soRepo.GetWithItemsAsync(settlement.BizId, ct);
        if (so is null || so.Status != SalesOrderStatus.Shipped) return;
        so.MarkSettled(settlement.Id);
        await uow.SaveChangesAsync(ct);
    }

    private async Task<Settlement> LoadAsync(long id, CancellationToken ct) =>
        await settleRepo.GetWithPaymentsAsync(id, ct) ?? throw new DomainException($"结算单 {id} 不存在");

    private async Task<SettlementDto> ToDtoAsync(Settlement s, CancellationToken ct)
    {
        var taxLines = await hard.GetTaxLinesAsync(s.Id, ct);
        return new SettlementDto(s.Id, s.SettleNo, s.BizType, s.BizId, s.CustomerId, s.Amount,
            s.DeductibleAmount, s.PaidAmount, s.CreditAmount, WorkOrder.Db(s.Status),
            s.Payments.Select(p => new SettlementPaymentDto(WorkOrder.Db(p.PayMethod), p.Amount,
                p.MemberCardId, p.CardTxnId, p.PaidAt)).ToList(), taxLines, s.RedFlushedAt, s.RedFlushOfId);
    }
}
