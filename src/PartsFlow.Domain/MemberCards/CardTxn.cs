using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MemberCards;

public class CardTxn : BaseEntity
{
    public long CardId { get; internal set; }
    public CardTxnType TxnType { get; private set; }
    public decimal AmountPrincipal { get; private set; }
    public decimal AmountGift { get; private set; }
    public int TimesChange { get; private set; }
    public long? ServiceItemId { get; private set; }
    public string? BizType { get; private set; }
    public long? BizId { get; private set; }
    public decimal RevenueConfirmed { get; private set; }
    public long? OperatorId { get; private set; }

    private CardTxn() { }

    internal static CardTxn Create(CardTxnType type, decimal principal, decimal gift, int timesChange,
        long? serviceItemId, decimal revenueConfirmed, long? operatorId, string? bizType = null, long? bizId = null) =>
        new()
        {
            TxnType = type,
            AmountPrincipal = principal,
            AmountGift = gift,
            TimesChange = timesChange,
            ServiceItemId = serviceItemId,
            RevenueConfirmed = revenueConfirmed,
            OperatorId = operatorId,
            BizType = bizType,
            BizId = bizId,
        };
}
