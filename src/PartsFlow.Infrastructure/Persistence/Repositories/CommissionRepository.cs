using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Commissions;

namespace PartsFlow.Infrastructure.Persistence.Repositories;

public class CommissionRepository(PartsFlowDbContext db, IStoreContext store) : ICommissionRepository
{
    public async Task<PagedResult<CommissionRecord>> ListRecordsAsync(DateOnly? from, DateOnly? to,
        long? userId, string? status, string? sourceType, string? commissionType, string? keyword,
        int page, int size, CancellationToken ct = default)
    {
        var q = Filter(db.CommissionRecords.AsNoTracking(), from, to, userId, sourceType, commissionType, keyword);
        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = status.Trim().ToLowerInvariant();
            q = q.Where(r => r.Status == st);
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(r => r.SettleDate).ThenByDescending(r => r.Id)
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<CommissionRecord>(total, rows);
    }

    public async Task<List<CommissionSummaryRow>> SummaryAsync(DateOnly? from, DateOnly? to, long? userId,
        string? commissionType, string? sourceType, string? keyword, CancellationToken ct = default)
    {
        var q = Filter(db.CommissionRecords.AsNoTracking(), from, to, userId, sourceType, commissionType, keyword);
        return await q.GroupBy(r => new { r.UserId, r.UserName })
            .Select(g => new CommissionSummaryRow
            {
                UserId = g.Key.UserId,
                UserName = g.Key.UserName,
                RecordCount = g.Count(),
                BaseTotal = g.Sum(x => x.Status == CommissionStatus.Reversed ? 0m : x.BaseAmount),
                PendingAmount = g.Sum(x => x.Status == CommissionStatus.Pending ? x.CommissionAmount : 0m),
                ConfirmedAmount = g.Sum(x => x.Status == CommissionStatus.Confirmed ? x.CommissionAmount : 0m),
                PaidAmount = g.Sum(x => x.Status == CommissionStatus.Paid ? x.CommissionAmount : 0m),
                ReversedAmount = g.Sum(x => x.Status == CommissionStatus.Reversed ? x.CommissionAmount : 0m),
            })
            .OrderByDescending(r => r.PaidAmount + r.ConfirmedAmount + r.PendingAmount)
            .ThenBy(r => r.UserId)
            .ToListAsync(ct);
    }

    private static IQueryable<CommissionRecord> Filter(IQueryable<CommissionRecord> q, DateOnly? from,
        DateOnly? to, long? userId, string? sourceType, string? commissionType, string? keyword)
    {
        if (from is DateOnly f) q = q.Where(r => r.SettleDate >= f);
        if (to is DateOnly t) q = q.Where(r => r.SettleDate <= t);
        if (userId is long uid) q = q.Where(r => r.UserId == uid);
        if (!string.IsNullOrWhiteSpace(sourceType))
        {
            var st = sourceType.Trim().ToLowerInvariant();
            q = q.Where(r => r.SourceType == st);
        }
        if (!string.IsNullOrWhiteSpace(commissionType))
        {
            var ctType = commissionType.Trim().ToLowerInvariant();
            q = q.Where(r => r.CommissionType == ctType);
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(r => r.SourceNo.Contains(k) || r.UserName.Contains(k)
                || r.RuleName.Contains(k) || r.SettlementNo.Contains(k));
        }
        return q;
    }

    public Task<bool> ExistsForSettlementAsync(long settlementId, CancellationToken ct = default) =>
        db.CommissionRecords.IgnoreQueryFilters()
            .AnyAsync(r => r.StoreId == store.StoreId && r.SettlementId == settlementId && r.DeletedAt == null, ct);

    public Task<List<CommissionRecord>> ListBySettlementAsync(long settlementId, CancellationToken ct = default) =>
        db.CommissionRecords
            .Where(r => r.SettlementId == settlementId && r.Status != CommissionStatus.Reversed)
            .OrderBy(r => r.Id).ToListAsync(ct);

    public Task<List<CommissionRecord>> ListBySourceAsync(string sourceType, long sourceId,
        CancellationToken ct = default) =>
        db.CommissionRecords
            .Where(r => r.SourceType == sourceType && r.SourceId == sourceId && r.Status != CommissionStatus.Reversed)
            .OrderBy(r => r.Id).ToListAsync(ct);

    public Task<List<CommissionRecord>> ListByIdsAsync(List<long> ids, CancellationToken ct = default) =>
        db.CommissionRecords.Where(r => ids.Contains(r.Id)).OrderBy(r => r.Id).ToListAsync(ct);

    public Task AddRecordAsync(CommissionRecord record, CancellationToken ct = default)
    {
        db.CommissionRecords.Add(record);
        return Task.CompletedTask;
    }

    public Task<List<CommissionRule>> ListActiveRulesAsync(DateOnly onDate, CancellationToken ct = default) =>
        db.CommissionRules.AsNoTracking()
            .Where(r => r.IsActive && r.EffectiveFrom <= onDate)
            .OrderByDescending(r => r.EffectiveFrom).ThenByDescending(r => r.Id).ToListAsync(ct);

    public async Task<List<CommissionRule>> ListRulesAsync(bool includeInactive, string? commissionType,
        CancellationToken ct = default)
    {
        var q = db.CommissionRules.AsNoTracking();
        if (!includeInactive) q = q.Where(r => r.IsActive);
        if (!string.IsNullOrWhiteSpace(commissionType))
        {
            var ctType = commissionType.Trim().ToLowerInvariant();
            q = q.Where(r => r.CommissionType == ctType);
        }
        return await q.OrderByDescending(r => r.IsActive).ThenByDescending(r => r.Id).ToListAsync(ct);
    }

    public Task<CommissionRule?> GetRuleAsync(long id, CancellationToken ct = default) =>
        db.CommissionRules.FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task AddRuleAsync(CommissionRule rule, CancellationToken ct = default)
    {
        db.CommissionRules.Add(rule);
        return Task.CompletedTask;
    }
}
