namespace PartsFlow.Domain.Common;

public abstract class BaseEntity
{
    public long Id { get; protected set; }
    public long StoreId { get; set; }
    public long? CreatedBy { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}
