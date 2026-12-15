using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Settlements;

public enum SettlementStatus { Unpaid, Partial, Paid, Credit, Closed }

public enum PayMethod { Cash, Wechat, Alipay, Bank, CardBalance, CardTimes, CardPackage, Credit }

public class Settlement : BaseEntity
{
    public string SettleNo { get; private set; } = null!;
    public string BizType { get; private set; } = null!;
    public long BizId { get; private set; }
    public long CustomerId { get; private set; }
    public decimal Amount { get; private set; }
    public decimal DeductibleAmount { get; set; }
    public SettlementStatus Status { get; private set; } = SettlementStatus.Unpaid;
    public long? CashierId { get; set; }
    public string InvoiceStatus { get; set; } = "none";
    public string? InvoiceInfo { get; set; }
    public DateTime? SettledAt { get; private set; }
    public DateTime? RedFlushedAt { get; private set; }
    public long? RedFlushOfId { get; set; }

    private readonly List<SettlementPayment> _payments = new();
    public IReadOnlyCollection<SettlementPayment> Payments => _payments;

    private Settlement() { }

    public static Settlement Create(string settleNo, string bizType, long bizId, long customerId, decimal amount,
        decimal deductibleAmount = 0m)
    {
        if (amount < 0) throw new DomainException("结算金额不能为负");
        return new Settlement
        {
            SettleNo = settleNo, BizType = bizType, BizId = bizId,
            CustomerId = customerId, Amount = amount, DeductibleAmount = deductibleAmount,
        };
    }

    public decimal PaidAmount => _payments.Sum(p => p.Amount);
    public decimal CreditAmount => Amount - PaidAmount;

    public SettlementPayment AddPayment(PayMethod method, decimal amount, long cashierId,
        long? memberCardId = null, long? cardTxnId = null)
    {
        if (RedFlushedAt is not null) throw new DomainException("结算单已红冲，不能再收款");
        if (Status is SettlementStatus.Paid or SettlementStatus.Closed)
            throw new DomainException("结算单已完成，不能再收款");
        if (amount <= 0 && method != PayMethod.Credit)
            throw new DomainException("支付金额必须大于0");
        if (method != PayMethod.Credit && PaidAmount + amount > Amount)
            throw new DomainException($"实收合计不能超过应收（{Amount}元）");

        var payment = new SettlementPayment(method, amount, cashierId, memberCardId, cardTxnId);
        _payments.Add(payment);
        Status = PaidAmount >= Amount ? SettlementStatus.Paid : SettlementStatus.Partial;
        SettledAt = DateTime.Now;
        CashierId = cashierId;
        return payment;
    }

    public void MarkCredit(long cashierId)
    {
        if (Status != SettlementStatus.Unpaid && Status != SettlementStatus.Partial)
            throw new DomainException("当前状态不允许挂账");
        Status = SettlementStatus.Credit;
        CashierId = cashierId;
        SettledAt = DateTime.Now;
    }

    public void AdjustAmount(decimal newAmount)
    {
        if (Status is SettlementStatus.Paid or SettlementStatus.Closed)
            throw new DomainException("结算单已完成，不能修改金额");
        if (newAmount < 0) throw new DomainException("结算金额不能为负");
        if (newAmount < PaidAmount)
            throw new DomainException($"新金额不能低于已收金额（已收 {PaidAmount}）");
        if (newAmount == Amount) throw new DomainException("新金额与当前金额相同");
        Amount = newAmount;
        if (Status != SettlementStatus.Credit)
            Status = PaidAmount >= Amount
                ? (PaidAmount > 0 ? SettlementStatus.Paid : SettlementStatus.Unpaid)
                : (PaidAmount > 0 ? SettlementStatus.Partial : SettlementStatus.Unpaid);
    }

    public void Close() => Status = SettlementStatus.Closed;

    public void MarkRedFlushed(DateTime now, long operatorId)
    {
        if (RedFlushedAt is not null) throw new DomainException("结算单已红冲");
        if (Status is SettlementStatus.Unpaid or SettlementStatus.Partial)
            throw new DomainException("未收款结算单不能红冲，请直接作废工单");
        RedFlushedAt = now;
        Status = SettlementStatus.Closed;
        UpdatedBy = operatorId;
    }
}
