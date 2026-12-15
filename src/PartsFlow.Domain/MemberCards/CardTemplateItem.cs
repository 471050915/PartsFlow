using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MemberCards;

public class CardTemplateItem : BaseEntity
{
    public long TemplateId { get; internal set; }
    public long ServiceItemId { get; set; }
    public int? Times { get; set; }
    public decimal TimesCost { get; set; } = 1m;
    public string? MaterialSpec { get; set; }

    internal static CardTemplateItem Create(long serviceItemId, int? times, decimal timesCost,
        string? materialSpec) => new()
    {
        ServiceItemId = serviceItemId, Times = times, TimesCost = timesCost, MaterialSpec = materialSpec,
    };
}
