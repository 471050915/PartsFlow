namespace PartsFlow.Domain.Rbac;

// 门店是核算主体，不属于任何门店，故不继承 BaseEntity（避免映射 store_id 自引用）
public class Store
{
    public long Id { get; set; }
    public string StoreNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? ShortName { get; set; }
    public string? Addr { get; set; }
    public string? Phone { get; set; }
    public bool Status { get; set; } = true;
    public long? CreatedBy { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class UserStore
{
    public long UserId { get; set; }
    public long StoreId { get; set; }
    public string AccessLevel { get; set; } = "write";
    public DateTime CreatedAt { get; set; }
}
