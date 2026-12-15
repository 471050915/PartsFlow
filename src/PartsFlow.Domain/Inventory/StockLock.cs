using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Inventory;

public class StockLock : BaseEntity
{
    public string BizType { get; set; } = "quotation";
    public long BizId { get; set; }
    public long? QuotationId { get; set; }
    public long? WoId { get; set; }
    public long WarehouseId { get; set; }
    public long PartId { get; set; }
    public decimal Qty { get; set; }
    public string Status { get; set; } = "locked";
    public DateTime? ReleasedAt { get; set; }

    public void Release(DateTime now)
    {
        if (Status != "locked") throw new DomainException("锁定记录不是生效状态");
        Status = "released";
        ReleasedAt = now;
    }

    public void Consume(DateTime now, long? woId = null)
    {
        if (Status != "locked") throw new DomainException("锁定记录不是生效状态");
        Status = "consumed";
        ReleasedAt = now;
        if (woId.HasValue) WoId = woId;
    }
}
