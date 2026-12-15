using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MemberCards;

public class MemberCard : BaseEntity
{
    public string CardNo { get; private set; } = null!;
    public long TemplateId { get; private set; }
    public long CustomerId { get; private set; }
    public CardStatus Status { get; private set; }
    public long? VehicleId { get; set; }
    public DateTime? SoldAt { get; private set; }
    public DateOnly? EffectiveAt { get; private set; }
    public DateOnly? ExpireAt { get; private set; }
    public int ExtendedTimes { get; private set; }
    public long? SoldBy { get; private set; }
    public string? SoldSettleNo { get; private set; }
    public long? TransferredFrom { get; private set; }

    public CardTemplate Template { get; private set; } = null!;

    private readonly List<CardTxn> _txns = new();
    public IReadOnlyCollection<CardTxn> Txns => _txns;

    private MemberCard() { }

    public static MemberCard Sell(string cardNo, CardTemplate template, long customerId, long? vehicleId,
        long operatorId, string? settleNo, DateTime now)
    {
        if (!template.Status)
            throw new DomainException("卡模板已下架");
        var card = new MemberCard
        {
            CardNo = cardNo,
            TemplateId = template.Id,
            CustomerId = customerId,
            VehicleId = vehicleId,
            Status = CardStatus.Active,
            SoldAt = now,
            EffectiveAt = DateOnly.FromDateTime(now),
            ExpireAt = template.ValidMonths > 0 ? DateOnly.FromDateTime(now.AddMonths(template.ValidMonths)) : null,
            SoldBy = operatorId,
            SoldSettleNo = settleNo,
        };
        // 售卡收款全额记现金流，本金记预收（revenue_confirmed=0），赠送金不入负债
        // 次数不在此发放：次卡总次数以模板 total_times 为准（视图 = total_times + Σ核销变动），避免双重计数
        card._txns.Add(CardTxn.Create(CardTxnType.Sale, template.SalePrice, template.GiftAmount,
            0, null, 0m, operatorId, "card_sale"));
        return card;
    }

    public decimal PrincipalBalance => _txns.Sum(t => t.AmountPrincipal);
    public decimal GiftBalance => _txns.Sum(t => t.AmountGift);

    public void AttachSaleSettlement(string settleNo) => SoldSettleNo = settleNo;

    public CardTxn Recharge(decimal amount, decimal gift, long operatorId, DateTime now)
    {
        if (Template is null || Template.CardType != CardType.Stored)
            throw new DomainException("仅储值卡支持充值");
        if (Status is CardStatus.Frozen or CardStatus.Refunded)
            throw new DomainException($"卡状态 {Db(Status)} 不可充值");
        if (amount <= 0) throw new DomainException("充值金额必须大于0");
        if (gift < 0) throw new DomainException("赠送金额不能为负");
        if (IsExpired(now)) throw new DomainException("卡已过期，不能充值");
        var txn = CardTxn.Create(CardTxnType.Recharge, amount, gift, 0, null, 0m,
            operatorId, "card_recharge");
        _txns.Add(txn);
        return txn;
    }

    public int RemainTimes(CardTemplate template) =>
        (template.TotalTimes ?? 0) + _txns.Sum(t => t.TimesChange);

    public int RemainTimesByItem(CardTemplate template, long serviceItemId)
    {
        var ti = template.Items.FirstOrDefault(i => i.ServiceItemId == serviceItemId)
            ?? throw new DomainException($"服务项目 {serviceItemId} 不在该卡可核销范围内");
        return (ti.Times ?? 0) + _txns.Where(t => t.ServiceItemId == serviceItemId).Sum(t => t.TimesChange);
    }

    public bool IsExpired(DateTime now) =>
        ExpireAt.HasValue && DateOnly.FromDateTime(now) > ExpireAt.Value;

    public bool IsInGracePeriod(CardTemplate template, DateTime now) =>
        IsExpired(now) && ExpireAt.HasValue &&
        DateOnly.FromDateTime(now) <= ExpireAt.Value.AddDays(template.GraceDays);

    public void Extend(CardTemplate template, long operatorId, DateTime now)
    {
        if (!IsInGracePeriod(template, now))
            throw new DomainException("不在宽限期内，无法延期");
        if (ExtendedTimes >= template.ExtendLimit)
            throw new DomainException($"已达延期次数上限（{template.ExtendLimit}次）");
        ExtendedTimes++;
        ExpireAt = DateOnly.FromDateTime(now.AddMonths(template.ValidMonths > 0 ? template.ValidMonths : 1));
        Status = CardStatus.Active;
        _txns.Add(CardTxn.Create(CardTxnType.Recharge, -template.ExtendFee, 0m, 0, null,
            template.ExtendFee, operatorId, "card_extend"));
    }

    public CardTxn RedeemTimes(CardTemplate template, long serviceItemId, int todayUsedCount,
        long operatorId, DateTime now, decimal surcharge = 0m, string? bizType = null, long? bizId = null)
    {
        ValidateCommon(template, todayUsedCount, now);
        var timesCost = (int)Math.Ceiling(template.GetTimesCost(serviceItemId));
        var remain = template.CardType == CardType.Package
            ? RemainTimesByItem(template, serviceItemId)
            : RemainTimes(template);
        if (remain < timesCost)
            throw new DomainException($"剩余次数不足（需{timesCost}次，剩{remain}次）");
        // 次卡核销按 售卡实收本金/总次数×倍率 摊销预收：本金递减=负债冲减，摊销额+补差确认收入
        var amortized = AmortizePerRedemption(template, timesCost);
        var txn = CardTxn.Create(CardTxnType.Consume, -amortized, surcharge, -timesCost, serviceItemId,
            amortized + surcharge, operatorId, bizType, bizId);
        _txns.Add(txn);
        return txn;
    }

    private decimal AmortizePerRedemption(CardTemplate template, int timesCost)
    {
        var principal = SalePrincipal > 0 ? SalePrincipal : template.SalePrice;
        var totalTimes = template.CardType == CardType.Package
            ? template.Items.Sum(i => i.Times ?? 0)
            : template.TotalTimes ?? 0;
        return totalTimes > 0 ? Math.Round(principal / totalTimes * timesCost, 2) : 0m;
    }

    private decimal SalePrincipal => _txns.Where(t => t.TxnType == CardTxnType.Sale).Sum(t => t.AmountPrincipal);

    public CardTxn RedeemStored(decimal consumeAmount, long operatorId, DateTime now,
        long? serviceItemId = null, string? bizType = null, long? bizId = null)
    {
        if (Status != CardStatus.Active)
            throw new DomainException($"卡状态 {Db(Status)} 不可核销");
        if (IsExpired(now))
            throw new DomainException("卡已过期");
        var total = PrincipalBalance + GiftBalance;
        if (total < consumeAmount)
            throw new DomainException($"储值余额不足（需{consumeAmount}，余{total}）");
        // 先扣赠送金再扣本金
        var fromGift = Math.Min(GiftBalance, consumeAmount);
        var fromPrincipal = consumeAmount - fromGift;
        var txn = CardTxn.Create(CardTxnType.Consume, -fromPrincipal, -fromGift, 0, serviceItemId,
            consumeAmount, operatorId, bizType, bizId);
        _txns.Add(txn);
        return txn;
    }

    public decimal CalcRefund(CardTemplate template)
    {
        if (template.CardType != CardType.Times)
            throw new DomainException("当前仅次卡支持按此规则折算退卡");
        // 本金已随核销摊销（见 RedeemTimes），剩余本金余额即应退额，两种 refund_rule 收敛为同一值
        var refund = Math.Round(PrincipalBalance, 2);
        return refund > 0 ? refund : 0m; // 赠送余额一律不退
    }

    public void Freeze() => Status = CardStatus.Frozen;

    public void Refund(decimal refundAmount, long operatorId)
    {
        _txns.Add(CardTxn.Create(CardTxnType.Refund, -refundAmount, -GiftBalance, 0, null,
            0m, operatorId, "card_refund"));
        Status = CardStatus.Refunded;
    }

    private void ValidateCommon(CardTemplate template, int todayUsedCount, DateTime now)
    {
        if (Status == CardStatus.Frozen)
            throw new DomainException("卡已挂失冻结");
        if (Status == CardStatus.Refunded)
            throw new DomainException("卡已退卡");
        if (IsExpired(now))
            throw new DomainException(IsInGracePeriod(template, now)
                ? $"卡在宽限期内，请先办理延期（手续费{template.ExtendFee}元）"
                : "卡已过期且超出宽限期");
        if (Status != CardStatus.Active)
            throw new DomainException($"卡状态 {Db(Status)} 不可核销");
        if (todayUsedCount >= template.DailyLimit)
            throw new DomainException($"今日核销次数已达上限（{template.DailyLimit}次/日）");
    }

    private static string Db(Enum e) => WorkOrders.WorkOrder.Db(e);
}
