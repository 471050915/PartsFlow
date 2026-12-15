using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MasterData;

public class ServiceItem : BaseEntity
{
    public string ItemCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public decimal StdHours { get; set; } = 1m;
    public decimal HourPrice { get; set; }
    public bool NeedQc { get; set; }
}

public class ServiceItemStorePrice : BaseEntity
{
    public long ServiceItemId { get; set; }
    public decimal HourPrice { get; set; }
}
