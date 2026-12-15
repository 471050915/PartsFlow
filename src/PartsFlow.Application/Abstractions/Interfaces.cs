using PartsFlow.Domain.Commissions;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IAuthService
{
    /// 校验用户对操作码（域:对象:动作）的权限；用户不存在/停用一律 false
    Task<bool> HasPermissionAsync(long userId, string permCode, CancellationToken ct = default);
    Task<IReadOnlyCollection<string>> GetPermissionsAsync(long userId, CancellationToken ct = default);
}

public interface IWorkOrderRepository
{
    Task<WorkOrder?> GetWithItemsAsync(long id, CancellationToken ct = default);
    Task AddAsync(WorkOrder workOrder, CancellationToken ct = default);
    Task<string> NextWoNoAsync(CancellationToken ct = default);
}

public interface IMemberCardRepository
{
    Task<Domain.MemberCards.MemberCard?> GetByCardNoAsync(string cardNo, CancellationToken ct = default);
    Task<Domain.MemberCards.MemberCard?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<int> CountTodayConsumesAsync(long cardId, CancellationToken ct = default);
    Task<bool> HasConsumeWithinAsync(long cardId, TimeSpan window, CancellationToken ct = default);
    Task AddAsync(Domain.MemberCards.MemberCard card, CancellationToken ct = default);
    Task<string> NextCardNoAsync(CancellationToken ct = default);
}

public interface ICardTemplateRepository
{
    Task<List<Domain.MemberCards.CardTemplate>> ListWithItemsAsync(bool includeInactive, CancellationToken ct = default);
    Task<Domain.MemberCards.CardTemplate?> GetWithItemsAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.MemberCards.CardTemplate template, CancellationToken ct = default);
    Task<bool> ExistsCodeAsync(string templateCode, long? exceptId, CancellationToken ct = default);
}

public interface IMasterDataRepository
{
    Task<Domain.MasterData.Supplier?> GetSupplierAsync(long id, CancellationToken ct = default);
    Task AddSupplierAsync(Domain.MasterData.Supplier supplier, CancellationToken ct = default);
    Task<string> NextSupplierNoAsync(CancellationToken ct = default);
    Task<bool> SupplierCreditCodeExistsAsync(string creditCode, long? exceptId, CancellationToken ct = default);

    Task<Domain.MasterData.Warehouse?> GetWarehouseAsync(long id, CancellationToken ct = default);
    Task<List<Domain.MasterData.Warehouse>> ListWarehousesAsync(CancellationToken ct = default);
    Task AddWarehouseAsync(Domain.MasterData.Warehouse warehouse, CancellationToken ct = default);
    Task<string> NextWarehouseCodeAsync(CancellationToken ct = default);
    Task ClearDefaultWarehouseAsync(long? keepId, CancellationToken ct = default);
    Task<List<string>> GetPartDeactivationBlocksAsync(long partId, CancellationToken ct = default);
    Task<List<string>> GetWarehouseDeactivationBlocksAsync(long warehouseId, CancellationToken ct = default);

    Task<Domain.MasterData.ServiceItem?> GetServiceItemAsync(long id, CancellationToken ct = default);
    Task<List<Domain.MasterData.ServiceItem>> ListServiceItemsAsync(CancellationToken ct = default);
    Task AddServiceItemAsync(Domain.MasterData.ServiceItem item, CancellationToken ct = default);
    Task<string> NextServiceItemCodeAsync(CancellationToken ct = default);

    Task<List<Domain.MasterData.PartPricePolicy>> ListPartPricePoliciesAsync(long partId, CancellationToken ct = default);
    Task<Domain.MasterData.PartPricePolicy?> GetPartPricePolicyAsync(long id, CancellationToken ct = default);
    Task AddPartPricePolicyAsync(Domain.MasterData.PartPricePolicy policy, CancellationToken ct = default);
    Task<bool> PartPricePolicyExistsAsync(long partId, long storeId, DateOnly effectiveFrom, long? exceptId, CancellationToken ct = default);
    Task<Dictionary<long, EffectivePartPrice>> GetEffectivePartPricesAsync(IReadOnlyCollection<long> partIds,
        long storeId, DateOnly onDate, CancellationToken ct = default);

    Task<List<Domain.MasterData.ServiceItemStorePrice>> ListServiceItemStorePricesAsync(long serviceItemId,
        CancellationToken ct = default);
    Task<Domain.MasterData.ServiceItemStorePrice?> GetServiceItemStorePriceAsync(long id, CancellationToken ct = default);
    Task<Domain.MasterData.ServiceItemStorePrice?> FindServiceItemStorePriceAsync(long serviceItemId, long storeId,
        CancellationToken ct = default);
    Task AddServiceItemStorePriceAsync(Domain.MasterData.ServiceItemStorePrice price, CancellationToken ct = default);
    void RemoveServiceItemStorePrice(Domain.MasterData.ServiceItemStorePrice price);

    Task<List<EmployeeStoreRow>> ListEmployeesAsync(CancellationToken ct = default);
    Task<List<Domain.Rbac.Store>> ListAllStoresAsync(CancellationToken ct = default);
    Task ReplaceUserStoresAsync(long userId, long primaryStoreId,
        IEnumerable<(long StoreId, string AccessLevel)> stores, CancellationToken ct = default);
}

public record EffectivePartPrice(decimal? RetailPrice, decimal? WholesalePrice, decimal? MemberPrice,
    decimal? MinSalePrice, long? PolicyStoreId, DateOnly? EffectiveFrom);

public interface IQuotationRepository
{
    Task<Domain.Quotations.Quotation?> GetWithItemsAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.Quotations.Quotation quotation, CancellationToken ct = default);
    Task<string> NextQuoteNoAsync(CancellationToken ct = default);
}

public interface IInsurerPriceRepository
{
    Task<Domain.Insurance.InsurerPriceItem?> GetAsync(long id, CancellationToken ct = default);
    Task<List<Domain.Insurance.InsurerPriceItem>> ListAsync(long? insurerId, CancellationToken ct = default);
    Task<Dictionary<Domain.Insurance.InsurerFeeType, decimal>> GetEffectiveMapAsync(long insurerId,
        string? carLevel, DateOnly onDate, CancellationToken ct = default);
    Task AddAsync(Domain.Insurance.InsurerPriceItem item, CancellationToken ct = default);
    Task RemoveAsync(long id, CancellationToken ct = default);
}

public interface ISettlementRepository
{
    Task<Domain.Settlements.Settlement?> GetWithPaymentsAsync(long id, CancellationToken ct = default);
    Task<Domain.Settlements.Settlement?> GetByBizAsync(string bizType, long bizId, CancellationToken ct = default);
    Task<decimal> GetCustomerOpenCreditAsync(long customerId, CancellationToken ct = default);
    Task AddAsync(Domain.Settlements.Settlement settlement, CancellationToken ct = default);
    Task<string> NextSettleNoAsync(CancellationToken ct = default);
}

public interface ICustomerRepository
{
    Task<Domain.MasterData.Customer?> GetByIdAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.MasterData.Customer customer, CancellationToken ct = default);
    Task<string> NextCustomerNoAsync(CancellationToken ct = default);
}

public interface IVehicleRepository
{
    Task<Domain.MasterData.Vehicle?> GetByIdAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.MasterData.Vehicle vehicle, CancellationToken ct = default);
}

public interface IPartRepository
{
    Task<Domain.MasterData.Part?> GetByIdAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.MasterData.Part part, CancellationToken ct = default);
    Task<bool> ExistsPartNoAsync(string partNo, long? exceptId, CancellationToken ct = default);
}

public interface IPurchaseOrderRepository
{
    Task<Domain.Purchasing.PurchaseOrder?> GetWithItemsAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.Purchasing.PurchaseOrder po, CancellationToken ct = default);
    Task<string> NextPoNoAsync(CancellationToken ct = default);
}

public interface ISalesOrderRepository
{
    Task<Domain.SalesOrders.SalesOrder?> GetWithItemsAsync(long id, CancellationToken ct = default);
    Task AddAsync(Domain.SalesOrders.SalesOrder so, CancellationToken ct = default);
    Task<string> NextSoNoAsync(CancellationToken ct = default);
}

public class DailyRevenueRow
{
    public DateOnly Day { get; set; }
    public string PayMethod { get; set; } = null!;
    public decimal Amount { get; set; }
    public long PayCount { get; set; }
}

public class TechPerfRow
{
    public long? TechId { get; set; }
    public string TechName { get; set; } = null!;
    public long WoCount { get; set; }
    public decimal LaborAmount { get; set; }
}

public class SlowMovingRow
{
    public long PartId { get; set; }
    public string PartNo { get; set; } = null!;
    public string PartName { get; set; } = null!;
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = null!;
    public decimal Qty { get; set; }
    public decimal CostAmount { get; set; }
    public DateTime? LastOutAt { get; set; }
    public long IdleDays { get; set; }
}

public class CustomerRankRow
{
    public long CustomerId { get; set; }
    public string CustomerNo { get; set; } = null!;
    public string CustomerName { get; set; } = null!;
    public long SettleCount { get; set; }
    public decimal PaidTotal { get; set; }
    public DateTime? LastPaidAt { get; set; }
}

public interface IReportRepository
{
    Task<List<DailyRevenueRow>> DailyRevenueAsync(DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<List<TechPerfRow>> TechPerformanceAsync(DateOnly from, DateOnly to, long? techId, CancellationToken ct = default);
    Task<List<SlowMovingRow>> SlowMovingAsync(int days, CancellationToken ct = default);
    Task<List<CustomerRankRow>> CustomerRankingAsync(DateOnly from, DateOnly to, int top, long? saId, CancellationToken ct = default);
}

public interface IApprovalRepository
{
    Task<Domain.Approvals.ApprovalLog?> GetAsync(long id, CancellationToken ct = default);
    Task<Domain.Approvals.ApprovalLog?> GetConsumableAsync(string bizType, long bizId, CancellationToken ct = default);
    Task<bool> HasPendingAsync(string bizType, long bizId, CancellationToken ct = default);
    Task<List<Domain.Approvals.ApprovalLog>> ListPendingAsync(string? bizType, CancellationToken ct = default);
    Task<List<string>> GetUserRoleCodesAsync(long userId, CancellationToken ct = default);
    Task AddAsync(Domain.Approvals.ApprovalLog log, CancellationToken ct = default);
}

public record StockRow(long WarehouseId, string WarehouseName, decimal Qty, decimal LockedQty,
    decimal Available, decimal CostAmount, decimal AvgCost);

public interface IStockRepository
{
    Task<Domain.Inventory.Stock?> GetAsync(long warehouseId, long partId, CancellationToken ct = default);
    Task<List<StockRow>> GetByPartAsync(long partId, CancellationToken ct = default);
    Task<long?> GetDefaultWarehouseIdAsync(CancellationToken ct = default);
    Task AddAsync(Domain.Inventory.Stock stock, CancellationToken ct = default);
    Task AddTxnAsync(Domain.Inventory.StockTxn txn, CancellationToken ct = default);
    Task<Domain.Inventory.StockTxn?> GetLastIssueTxnAsync(long refItemId, string? serialNo, CancellationToken ct = default);
    Task<Domain.Inventory.PartSerial?> GetSerialAsync(long partId, string serialNo, CancellationToken ct = default);
    Task AddSerialAsync(Domain.Inventory.PartSerial serial, CancellationToken ct = default);
}

// ===== 列表/搜索（前端选择器与列表页）=====

public record PagedResult<T>(int Total, List<T> Rows);

public class PartSearchRow
{
    public long Id { get; set; }
    public string PartNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? PinyinCode { get; set; }
    public string? Brand { get; set; }
    public string? Spec { get; set; }
    public string Unit { get; set; } = null!;
    public string QualityGrade { get; set; } = null!;
    public bool SerialManaged { get; set; }
    public decimal? RetailPrice { get; set; }
    public decimal? MemberPrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? MinSalePrice { get; set; }
    public decimal StockQty { get; set; }
}

public class CustomerSearchRow
{
    public long Id { get; set; }
    public string CustomerNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Phone { get; set; } = null!;
    public string CustType { get; set; } = null!;
    public decimal CreditLimit { get; set; }
}

public class VehicleSearchRow
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = null!;
    public string PlateNo { get; set; } = null!;
    public string? Brand { get; set; }
    public string? Series { get; set; }
    public string? ModelYear { get; set; }
    public string? Vin { get; set; }
    public string? CarType { get; set; }
    public string? CarLevel { get; set; }
}

public class WorkOrderListRow
{
    public long Id { get; set; }
    public string WoNo { get; set; } = null!;
    public string WoType { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string CustomerName { get; set; } = null!;
    public string PlateNo { get; set; } = null!;
    public string? Brand { get; set; }
    public string? Series { get; set; }
    public int? IntakeMileage { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public long? SettlementId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class QuotationListRow
{
    public long Id { get; set; }
    public string QuoteNo { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string CustomerName { get; set; } = null!;
    public string PlateNo { get; set; } = null!;
    public decimal TotalAmount { get; set; }
    public DateOnly? ValidUntil { get; set; }
    public long? WoId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SettlementListRow
{
    public long Id { get; set; }
    public string SettleNo { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string BizType { get; set; } = null!;
    public long BizId { get; set; }
    public string CustomerName { get; set; } = null!;
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class UserOptionRow
{
    public long Id { get; set; }
    public string Username { get; set; } = null!;
    public string RealName { get; set; } = null!;
}

public class SupplierRow
{
    public long Id { get; set; }
    public string SupplierNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? CreditCode { get; set; }
    public string? Contact { get; set; }
    public string? Phone { get; set; }
    public string? Addr { get; set; }
    public string SettleType { get; set; } = null!;
    public int CreditPeriodDays { get; set; }
    public string? Remark { get; set; }
}

public class WarehouseRow
{
    public long Id { get; set; }
    public string WarehouseCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Addr { get; set; }
    public bool IsDefault { get; set; }
    public bool Status { get; set; }
}

public class ServiceItemRow
{
    public long Id { get; set; }
    public string ItemCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public decimal StdHours { get; set; }
    public decimal HourPrice { get; set; }
    public decimal BaseHourPrice { get; set; }
    public bool NeedQc { get; set; }
}

public class PartPricePolicyRow
{
    public long Id { get; set; }
    public long PartId { get; set; }
    public long StoreId { get; set; }
    public string StoreName { get; set; } = null!;
    public decimal? RetailPrice { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? MemberPrice { get; set; }
    public decimal? MinSalePrice { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public bool IsActive { get; set; }
    public string? Remark { get; set; }
}

public class ServiceItemStorePriceRow
{
    public long Id { get; set; }
    public long ServiceItemId { get; set; }
    public long StoreId { get; set; }
    public string StoreName { get; set; } = null!;
    public decimal HourPrice { get; set; }
}

public class EmployeeStoreRow
{
    public long Id { get; set; }
    public string Username { get; set; } = null!;
    public string RealName { get; set; } = null!;
    public string? Phone { get; set; }
    public bool Status { get; set; }
    public string RoleCodes { get; set; } = "";
    public string RoleNames { get; set; } = "";
    public long PrimaryStoreId { get; set; }
    public string PrimaryStoreName { get; set; } = "";
    public List<EmployeeManagedStoreRow> Stores { get; set; } = [];
}

public class EmployeeManagedStoreRow
{
    public long StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public string AccessLevel { get; set; } = "write";
    public bool IsPrimary { get; set; }
}

public class StockListRow
{
    public long PartId { get; set; }
    public string PartNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Brand { get; set; }
    public string? Spec { get; set; }
    public string Unit { get; set; } = null!;
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = null!;
    public decimal Qty { get; set; }
    public decimal LockedQty { get; set; }
    public decimal Available { get; set; }
    public decimal? CostAmount { get; set; }
    public decimal? AvgCost { get; set; }
    public decimal InTransitQty { get; set; }
}

public class StockTxnRow
{
    public long Id { get; set; }
    public string TxnType { get; set; } = null!;
    public long PartId { get; set; }
    public string PartNo { get; set; } = null!;
    public string PartName { get; set; } = null!;
    public string WarehouseName { get; set; } = null!;
    public decimal QtyChange { get; set; }
    public decimal? CostPrice { get; set; }
    public decimal? CostAmount { get; set; }
    public string? BizType { get; set; }
    public long? BizId { get; set; }
    public string? SerialNo { get; set; }
    public string OperatorName { get; set; } = null!;
    public string? Remark { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SerialOptionRow
{
    public long Id { get; set; }
    public string SerialNo { get; set; } = null!;
    public decimal? CostPrice { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CardListRow
{
    public long Id { get; set; }
    public string CardNo { get; set; } = null!;
    public long TemplateId { get; set; }
    public string TemplateName { get; set; } = null!;
    public string CardType { get; set; } = null!;
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = null!;
    public string Status { get; set; } = null!;
    public decimal PrincipalBalance { get; set; }
    public decimal GiftBalance { get; set; }
    public int? RemainTimes { get; set; }
    public DateOnly? ExpireAt { get; set; }
    public DateTime? SoldAt { get; set; }
}

public class CardTemplateItemRow
{
    public long ServiceItemId { get; set; }
    public string ServiceItemName { get; set; } = null!;
    public int? Times { get; set; }
    public decimal TimesCost { get; set; }
    public string? MaterialSpec { get; set; }
}

public class CardTemplateRow
{
    public long Id { get; set; }
    public string TemplateCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string CardType { get; set; } = null!;
    public decimal SalePrice { get; set; }
    public int ValidMonths { get; set; }
    public int? TotalTimes { get; set; }
    public int DailyLimit { get; set; }
    public decimal GiftAmount { get; set; }
    public decimal DiscountRate { get; set; }
    public bool Status { get; set; }
    public List<CardTemplateItemRow> Items { get; set; } = new();
}

public class PurchaseOrderListRow
{
    public long Id { get; set; }
    public string PoNo { get; set; } = null!;
    public long SupplierId { get; set; }
    public string SupplierName { get; set; } = null!;
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = null!;
    public string Status { get; set; } = null!;
    public DateOnly OrderDate { get; set; }
    public DateOnly? ExpectedAt { get; set; }
    public decimal OrderAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SalesOrderListRow
{
    public long Id { get; set; }
    public string SoNo { get; set; } = null!;
    public string SoType { get; set; } = null!;
    public long CustomerId { get; set; }
    public string CustomerName { get; set; } = null!;
    public long WarehouseId { get; set; }
    public string WarehouseName { get; set; } = null!;
    public string Status { get; set; } = null!;
    public decimal TotalAmount { get; set; }
    public int ItemCount { get; set; }
    public long? SettlementId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class InsurerOptionRow
{
    public long Id { get; set; }
    public string CustomerNo { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Phone { get; set; } = null!;
}

public class InsuranceClaimRow
{
    public long WoId { get; set; }
    public string WoNo { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string CustomerName { get; set; } = null!;
    public string PlateNo { get; set; } = null!;
    public string? CarLevel { get; set; }
    public long? InsurerId { get; set; }
    public string? InsurerName { get; set; }
    public string? ClaimNo { get; set; }
    public decimal? LossAssessAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal? LossVarianceRate { get; set; }
    public string? LossOverBearer { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class InsurerPriceRow
{
    public long Id { get; set; }
    public long InsurerId { get; set; }
    public string InsurerName { get; set; } = null!;
    public string CarLevel { get; set; } = null!;
    public string FeeType { get; set; } = null!;
    public decimal PriceValue { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public class CommissionSummaryRow
{
    public long UserId { get; set; }
    public string UserName { get; set; } = "";
    public long RecordCount { get; set; }
    public decimal BaseTotal { get; set; }
    public decimal PendingAmount { get; set; }
    public decimal ConfirmedAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ReversedAmount { get; set; }
}

public interface ICommissionRepository
{
    Task<PagedResult<CommissionRecord>> ListRecordsAsync(DateOnly? from, DateOnly? to, long? userId,
        string? status, string? sourceType, string? commissionType, string? keyword, int page, int size,
        CancellationToken ct = default);
    Task<List<CommissionSummaryRow>> SummaryAsync(DateOnly? from, DateOnly? to, long? userId,
        string? commissionType, string? sourceType, string? keyword, CancellationToken ct = default);
    Task<bool> ExistsForSettlementAsync(long settlementId, CancellationToken ct = default);
    Task<List<CommissionRecord>> ListBySettlementAsync(long settlementId, CancellationToken ct = default);
    Task<List<CommissionRecord>> ListBySourceAsync(string sourceType, long sourceId, CancellationToken ct = default);
    Task<List<CommissionRecord>> ListByIdsAsync(List<long> ids, CancellationToken ct = default);
    Task AddRecordAsync(CommissionRecord record, CancellationToken ct = default);
    Task<List<CommissionRule>> ListActiveRulesAsync(DateOnly onDate, CancellationToken ct = default);
    Task<List<CommissionRule>> ListRulesAsync(bool includeInactive, string? commissionType, CancellationToken ct = default);
    Task<CommissionRule?> GetRuleAsync(long id, CancellationToken ct = default);
    Task AddRuleAsync(CommissionRule rule, CancellationToken ct = default);
}

public interface ISearchRepository
{
    Task<PagedResult<PartSearchRow>> SearchPartsAsync(string? keyword, int page, int size, CancellationToken ct = default);
    Task<PagedResult<CustomerSearchRow>> SearchCustomersAsync(string? keyword, int page, int size, CancellationToken ct = default);
    Task<PagedResult<VehicleSearchRow>> SearchVehiclesAsync(long? customerId, string? keyword, int page, int size, CancellationToken ct = default);
    Task<VehicleSearchRow?> GetVehicleAsync(long id, CancellationToken ct = default);
    Task<PagedResult<WorkOrderListRow>> ListWorkOrdersAsync(string? status, string? keyword, int page, int size, long? techId, CancellationToken ct = default);
    Task<PagedResult<QuotationListRow>> ListQuotationsAsync(string? status, string? keyword, int page, int size, CancellationToken ct = default);
    Task<PagedResult<SettlementListRow>> ListSettlementsAsync(string? status, string? keyword, int page, int size, CancellationToken ct = default);
    Task<List<UserOptionRow>> ListUsersAsync(string? roleCode, CancellationToken ct = default);
    Task<PagedResult<SupplierRow>> ListSuppliersAsync(string? keyword, int page, int size, CancellationToken ct = default);
    Task<List<WarehouseRow>> ListWarehousesAsync(CancellationToken ct = default);
    Task<PagedResult<ServiceItemRow>> ListServiceItemsAsync(string? keyword, int page, int size, CancellationToken ct = default);
    Task<PagedResult<StockListRow>> ListStocksAsync(long? warehouseId, string? keyword, bool onlyInStock, int page, int size, CancellationToken ct = default);
    Task<PagedResult<StockTxnRow>> ListStockTxnsAsync(long? warehouseId, string? txnType, string? keyword, DateOnly? from, DateOnly? to, int page, int size, CancellationToken ct = default);
    Task<List<SerialOptionRow>> ListInStockSerialsAsync(long partId, long? warehouseId, CancellationToken ct = default);
    Task<PagedResult<CardListRow>> ListCardsAsync(string? status, string? keyword, int page, int size, CancellationToken ct = default);
    Task<List<CardTemplateRow>> ListCardTemplatesAsync(bool includeInactive, CancellationToken ct = default);
    Task<PagedResult<PurchaseOrderListRow>> ListPurchaseOrdersAsync(string? status, string? keyword, int page, int size, CancellationToken ct = default);
    Task<PagedResult<SalesOrderListRow>> ListSalesOrdersAsync(string? status, string? keyword, int page, int size, CancellationToken ct = default);
    Task<List<InsurerOptionRow>> ListInsurersAsync(CancellationToken ct = default);
    Task<PagedResult<InsuranceClaimRow>> ListInsuranceClaimsAsync(string? status, string? keyword, int page, int size, CancellationToken ct = default);
    Task<List<InsurerPriceRow>> ListInsurerPricesAsync(long? insurerId, CancellationToken ct = default);
}
