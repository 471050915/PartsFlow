using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;

namespace PartsFlow.Infrastructure.Persistence.Repositories;

public class StoreRepository(PartsFlowDbContext db) : IStoreRepository
{
    public async Task<List<StoreAccessRow>> ListAccessibleStoresAsync(long userId,
        CancellationToken ct = default)
    {
        var rows = await (from us in db.UserStores
                          join s in db.Stores on us.StoreId equals s.Id
                          where us.UserId == userId && s.Status
                          orderby s.Id
                          select new StoreAccessRow(s.Id, s.StoreNo, s.Name, us.AccessLevel))
            .ToListAsync(ct);
        if (rows.Count > 0) return rows;

        // 未配置授权时回退主属门店（app_user.store_id），保证老账号可用
        var home = await GetHomeStoreIdAsync(userId, ct);
        if (home is null) return rows;
        var store = await db.Stores.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == home && s.Status, ct);
        if (store is not null)
            rows.Add(new StoreAccessRow(store.Id, store.StoreNo, store.Name, "write"));
        return rows;
    }

    public Task<long?> GetHomeStoreIdAsync(long userId, CancellationToken ct = default) =>
        db.AppUsers.Where(u => u.Id == userId)
            .Select(u => u.StoreId > 0 ? (long?)u.StoreId : null)
            .FirstOrDefaultAsync(ct);

    public Task<bool> IsActiveUserAsync(long userId, CancellationToken ct = default) =>
        db.AppUsers.AnyAsync(u => u.Id == userId && u.Status, ct);
}
