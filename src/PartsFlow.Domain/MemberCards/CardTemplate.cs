using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MemberCards;

public class CardTemplate : BaseEntity
{
    public string TemplateCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public CardType CardType { get; set; }
    public decimal SalePrice { get; set; }
    public int ValidMonths { get; set; } = 12;
    public int? TotalTimes { get; set; }
    public int DailyLimit { get; set; } = 1;
    public string? CarTypeSurcharge { get; set; }
    public decimal GiftAmount { get; set; }
    public decimal DiscountRate { get; set; } = 100m;
    public string RefundRule { get; set; } = "list_price";
    public bool Transferable { get; set; }
    public bool MultiVehicle { get; set; }
    public int MaxVehicles { get; set; } = 3;
    public int ExpireRemindDays { get; set; } = 30;
    public int GraceDays { get; set; } = 30;
    public decimal ExtendFee { get; set; }
    public int ExtendLimit { get; set; } = 1;
    public bool CrossStore { get; set; }
    public decimal SalesCommission { get; set; }
    public bool Status { get; set; } = true;

    private readonly List<CardTemplateItem> _items = new();
    public IReadOnlyCollection<CardTemplateItem> Items => _items;

    public void AddItem(long serviceItemId, int? times, decimal timesCost, string? materialSpec = null)
    {
        if (_items.Any(i => i.ServiceItemId == serviceItemId))
            throw new DomainException("同一服务项目不能重复配置");
        if (timesCost <= 0) throw new DomainException("扣次倍率必须大于0");
        _items.Add(CardTemplateItem.Create(serviceItemId, times, timesCost, materialSpec));
    }

    public void ReplaceItems(IEnumerable<(long ServiceItemId, int? Times, decimal TimesCost, string? MaterialSpec)> items)
    {
        _items.Clear();
        foreach (var i in items)
            AddItem(i.ServiceItemId, i.Times, i.TimesCost, i.MaterialSpec);
    }

    public decimal GetTimesCost(long serviceItemId)
    {
        var item = _items.FirstOrDefault(i => i.ServiceItemId == serviceItemId)
            ?? throw new DomainException($"服务项目 {serviceItemId} 不在该卡可核销范围内");
        return item.TimesCost;
    }
}
