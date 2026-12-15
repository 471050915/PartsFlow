using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PartsFlow.Application.Abstractions;
using PartsFlow.Infrastructure.Persistence;
using PartsFlow.Infrastructure.Persistence.Repositories;

namespace PartsFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<PartsFlowDbContext>(options =>
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString),
                    my => my.EnableRetryOnFailure(2))
                .UseSnakeCaseNamingConvention());

        services.AddMemoryCache();
        services.AddScoped<StoreContext>();
        services.AddScoped<IStoreContext>(sp => sp.GetRequiredService<StoreContext>());
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PartsFlowDbContext>());
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IStoreRepository, StoreRepository>();
        services.AddScoped<IWorkOrderRepository, WorkOrderRepository>();
        services.AddScoped<IMemberCardRepository, MemberCardRepository>();
        services.AddScoped<ICardTemplateRepository, CardTemplateRepository>();
        services.AddScoped<IMasterDataRepository, MasterDataRepository>();
        services.AddScoped<IQuotationRepository, QuotationRepository>();
        services.AddScoped<ISettlementRepository, SettlementRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IPartRepository, PartRepository>();
        services.AddScoped<IPartArchiveRepository, PartArchiveRepository>();
        services.AddScoped<IInsurerPriceRepository, InsurerPriceRepository>();
        services.AddScoped<IPurchaseOrderRepository, PurchaseOrderRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<IApprovalRepository, ApprovalRepository>();
        services.AddScoped<ISalesOrderRepository, SalesOrderRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<ISearchRepository, SearchRepository>();
        services.AddScoped<IHardRulesRepository, HardRulesRepository>();
        services.AddScoped<ICommissionRepository, CommissionRepository>();
        return services;
    }
}
