namespace PartsFlow.Application.Abstractions;

/// <summary>当前请求的门店上下文（由 Api 中间件按 X-Store-Id + 用户授权解析）。</summary>
public interface IStoreContext
{
    long StoreId { get; }
    long? UserId { get; }
    bool CanWrite { get; }
}

public record StoreAccessRow(long Id, string StoreNo, string Name, string Access);

public interface IStoreRepository
{
    /// <summary>用户可访问的门店（显式 user_store 授权，未授权时回退主属门店）。</summary>
    Task<List<StoreAccessRow>> ListAccessibleStoresAsync(long userId, CancellationToken ct = default);
    Task<long?> GetHomeStoreIdAsync(long userId, CancellationToken ct = default);
    Task<bool> IsActiveUserAsync(long userId, CancellationToken ct = default);
}
