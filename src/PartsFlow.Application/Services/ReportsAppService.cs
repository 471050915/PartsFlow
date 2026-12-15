using PartsFlow.Application.Abstractions;

namespace PartsFlow.Application.Services;

public class ReportsAppService(IReportRepository reportRepo)
{
    public Task<List<DailyRevenueRow>> DailyRevenueAsync(DateOnly from, DateOnly to,
        CancellationToken ct = default) => reportRepo.DailyRevenueAsync(from, to, ct);

    public Task<List<TechPerfRow>> TechPerformanceAsync(DateOnly from, DateOnly to, long? techId,
        CancellationToken ct = default) => reportRepo.TechPerformanceAsync(from, to, techId, ct);

    public Task<List<SlowMovingRow>> SlowMovingAsync(int days, CancellationToken ct = default) =>
        reportRepo.SlowMovingAsync(days, ct);

    public Task<List<CustomerRankRow>> CustomerRankingAsync(DateOnly from, DateOnly to, int top, long? saId,
        CancellationToken ct = default) => reportRepo.CustomerRankingAsync(from, to, top, saId, ct);
}
