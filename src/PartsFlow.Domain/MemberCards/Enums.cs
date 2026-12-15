namespace PartsFlow.Domain.MemberCards;

public enum CardType { Times, Stored, Period, Package }

public enum CardStatus { Inactive, Active, Frozen, Expired, UsedUp, Refunded }

public enum CardTxnType { Sale, Recharge, Consume, Refund, TransferIn, TransferOut, ExpireClear }
