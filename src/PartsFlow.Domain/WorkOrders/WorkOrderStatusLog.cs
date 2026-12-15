namespace PartsFlow.Domain.WorkOrders;

public class WorkOrderStatusLog
{
    public long Id { get; private set; }
    public long WoId { get; internal set; }
    public string? FromStatus { get; internal set; }
    public string ToStatus { get; internal set; } = null!;
    public string Action { get; internal set; } = null!;
    public long OperatorId { get; internal set; }
    public string? Attachments { get; set; }
    public string? Remark { get; internal set; }
    public long StoreId { get; set; }
    public DateTime CreatedAt { get; set; }
}
