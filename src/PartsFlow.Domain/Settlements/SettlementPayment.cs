namespace PartsFlow.Domain.Settlements;

public class SettlementPayment
{
    public long Id { get; private set; }
    public long SettlementId { get; internal set; }
    public PayMethod PayMethod { get; private set; }
    public decimal Amount { get; private set; }
    public long? MemberCardId { get; private set; }
    public long? CardTxnId { get; private set; }

    internal void LinkCard(long memberCardId, long cardTxnId)
    {
        MemberCardId = memberCardId;
        CardTxnId = cardTxnId;
    }
    public DateTime PaidAt { get; private set; }
    public long StoreId { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    private SettlementPayment() { }

    internal SettlementPayment(PayMethod method, decimal amount, long cashierId, long? memberCardId, long? cardTxnId)
    {
        PayMethod = method;
        Amount = amount;
        MemberCardId = memberCardId;
        CardTxnId = cardTxnId;
        PaidAt = DateTime.Now;
        CreatedBy = cashierId;
    }
}
