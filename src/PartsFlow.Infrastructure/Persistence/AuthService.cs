using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PartsFlow.Application.Abstractions;

namespace PartsFlow.Infrastructure.Persistence;

public class AuthService(PartsFlowDbContext db, IMemoryCache cache) : IAuthService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    public async Task<bool> HasPermissionAsync(long userId, string permCode, CancellationToken ct = default)
    {
        var codes = await GetPermissionsAsync(userId, ct);
        return codes.Contains(permCode);
    }

    public async Task<IReadOnlyCollection<string>> GetPermissionsAsync(long userId, CancellationToken ct = default)
    {
        var codes = await cache.GetOrCreateAsync($"auth:perms:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTtl;
            var active = await db.AppUsers.AnyAsync(u => u.Id == userId && u.Status, ct);
            if (!active) return (IReadOnlyCollection<string>)Array.Empty<string>();
            var list = await (from ur in db.UserRoles
                              join rp in db.RolePermissions on ur.RoleId equals rp.RoleId
                              join p in db.Permissions on rp.PermId equals p.Id
                              where ur.UserId == userId
                              select p.PermCode).ToListAsync(ct);
            return list.OrderBy(c => c, StringComparer.Ordinal).ToArray();
        });
        return codes ?? Array.Empty<string>();
    }
}
