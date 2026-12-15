using PartsFlow.Application.Abstractions;

namespace PartsFlow.Infrastructure.Persistence;

/// <summary>请求级门店上下文；属性由 Api 的身份中间件在管道入口写入。</summary>
public class StoreContext : IStoreContext
{
    public long StoreId { get; set; } = 1;
    public long? UserId { get; set; }
    public bool CanWrite { get; set; } = true;
}
