using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;

namespace PartsFlow.Application.Services;

public partial class HardRulesAppService
{
    public Task<PagedResult<AuditLogRow>> ListAuditLogsAsync(string? bizType, string? keyword,
        DateTime? from, DateTime? to, int page = 1, int size = 20, CancellationToken ct = default) =>
        hr.ListAuditLogsAsync(bizType, keyword, from, to, page, size, ct);
}
