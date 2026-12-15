using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;

namespace PartsFlow.Infrastructure.Persistence;

/// <summary>门店价解析：同门店最新生效政策 → 全网默认政策(store_id=0) → 配件基础价。</summary>
internal static class PricingResolver
{
    public static async Task<Dictionary<long, EffectivePartPrice>> ResolvePartsAsync(PartsFlowDbContext db,
        IReadOnlyCollection<long> partIds, long storeId, DateOnly onDate, CancellationToken ct = default)
    {
        var result = new Dictionary<long, EffectivePartPrice>();
        if (partIds.Count == 0) return result;
        var ids = partIds.Distinct().ToList();

        var bases = await db.Parts.IgnoreQueryFilters().AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.RetailPrice, p.WholesalePrice, p.MemberPrice })
            .ToListAsync(ct);

        var policies = await db.PartPricePolicies.AsNoTracking()
            .Where(p => ids.Contains(p.PartId)
                        && (p.StoreId == storeId || p.StoreId == 0)
                        && p.EffectiveFrom <= onDate && p.IsActive)
            .ToListAsync(ct);

        var storeRows = policies.Where(p => p.StoreId == storeId)
            .GroupBy(p => p.PartId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id).First());
        var defaultRows = policies.Where(p => p.StoreId == 0)
            .GroupBy(p => p.PartId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id).First());

        foreach (var b in bases)
        {
            storeRows.TryGetValue(b.Id, out var sr);
            defaultRows.TryGetValue(b.Id, out var dr);
            result[b.Id] = new EffectivePartPrice(
                sr?.RetailPrice ?? dr?.RetailPrice ?? b.RetailPrice,
                sr?.WholesalePrice ?? dr?.WholesalePrice ?? b.WholesalePrice,
                sr?.MemberPrice ?? dr?.MemberPrice ?? b.MemberPrice,
                sr?.MinSalePrice ?? dr?.MinSalePrice,
                sr?.StoreId ?? (dr is not null ? 0 : null),
                sr?.EffectiveFrom ?? dr?.EffectiveFrom);
        }
        return result;
    }
}
