using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Abstractions;

public record WarehouseStockOption(long WarehouseId, string WarehouseName, decimal Available);
public record PartOptionRow(long Id, string PartNo, string Name, decimal? RetailPrice, decimal StockQty);
public record PaySummaryRow(string PayMethod, decimal Amount, int Count);
public record WarehouseStoreOption(long Id, string Name, string WarehouseCode, long StoreId,
    string? StoreName, bool IsDefault);
public record AuditLogRow(long Id, string BizType, long BizId, string? BizNo, string Action, string Summary,
    string? BeforeJson, string? AfterJson, long? OperatorId, string? OperatorName, string CreatedAt);
public record PartPriceHistoryRow(long PartId, string PartName, decimal? LastPrice, decimal? MinPrice, decimal? MaxPrice, int OrderCount);

public interface IHardRulesRepository
{
    // 环检 / 质检
    Task<WorkOrderInspection?> GetInspectionAsync(long woId, CancellationToken ct = default);
    Task AddInspectionAsync(WorkOrderInspection inspection, CancellationToken ct = default);
    Task<List<WorkOrderQuality>> ListQualityAsync(long woId, CancellationToken ct = default);
    Task AddQualityAsync(WorkOrderQuality q, CancellationToken ct = default);
    Task<WorkOrder?> GetWorkOrderTrackedAsync(long id, CancellationToken ct = default);

    // 作废 / 锁货
    Task<List<StockLock>> ListActiveLocksAsync(long? woId, long? quotationId, CancellationToken ct = default);
    Task<List<StockLock>> ListLocksByQuotationAsync(long quotationId, CancellationToken ct = default);
    Task<List<StockLock>> ListLocksByWoAsync(long woId, CancellationToken ct = default);
    Task AddLockAsync(StockLock stockLock, CancellationToken ct = default);
    Task<List<StockTxn>> ListWoMaterialTxnsAsync(long woId, CancellationToken ct = default);
    Task<Settlement?> GetActiveSettlementAsync(string bizType, long bizId, CancellationToken ct = default);
    Task<Stock?> GetStockTrackedAsync(long warehouseId, long partId, CancellationToken ct = default);
    Task<List<WarehouseStockOption>> GetOtherWarehouseStockAsync(long partId, long excludeWarehouseId,
        CancellationToken ct = default);
    Task<List<PartOptionRow>> FindSubstitutePartsAsync(string keyword, long excludePartId,
        CancellationToken ct = default);

    // 报价版本
    Task<Quotation?> GetQuotationTrackedAsync(long id, CancellationToken ct = default);
    Task<List<QuotationVersion>> ListVersionsAsync(long quotationId, CancellationToken ct = default);
    Task AddVersionAsync(QuotationVersion version, CancellationToken ct = default);
    Task<QuotationVersion?> GetVersionTrackedAsync(long quotationId, int versionNo, CancellationToken ct = default);

    // 结算：税额 / 日结 / 红冲
    Task AddTaxLineAsync(SettlementTaxLine line, CancellationToken ct = default);
    Task<List<SettlementTaxLine>> ListTaxLinesAsync(long settlementId, CancellationToken ct = default);
    Task<List<PaySummaryRow>> GetPaySummaryAsync(DateOnly date, CancellationToken ct = default);
    Task<DailyClose?> FindDailyCloseAsync(DateOnly date, string shift, CancellationToken ct = default);
    Task<List<DailyClose>> ListDailyClosesAsync(CancellationToken ct = default);
    Task AddDailyCloseAsync(DailyClose close, CancellationToken ct = default);
    Task<List<SettlementRedflush>> ListRedflushAsync(long? settlementId, CancellationToken ct = default);
    Task AddRedflushAsync(SettlementRedflush redflush, CancellationToken ct = default);
    Task<Settlement?> GetSettlementTrackedAsync(long id, CancellationToken ct = default);
    Task<long?> GetRedflushedSettlementIdAsync(string bizType, long bizId, CancellationToken ct = default);
    Task<int?> GetOldestCreditDaysAsync(long customerId, CancellationToken ct = default);

    // 采购单据链
    Task<string> NextNoAsync(string table, string column, string prefix, int digits, CancellationToken ct = default);
    Task<PurchaseRequisition?> GetRequisitionAsync(long id, CancellationToken ct = default);
    Task<List<PurchaseRequisition>> ListRequisitionsAsync(CancellationToken ct = default);
    Task AddRequisitionAsync(PurchaseRequisition req, CancellationToken ct = default);
    Task AddReceiptAsync(PurchaseReceipt receipt, CancellationToken ct = default);
    Task<PurchaseReceipt?> GetReceiptAsync(long id, CancellationToken ct = default);
    Task<List<PurchaseReceipt>> ListReceiptsByPoAsync(long poId, CancellationToken ct = default);
    Task<PurchaseInbound?> GetInboundAsync(long id, CancellationToken ct = default);
    Task<List<PurchaseInbound>> ListInboundsByPoAsync(long poId, CancellationToken ct = default);
    Task AddInboundAsync(PurchaseInbound inbound, CancellationToken ct = default);
    Task<List<PurchaseInboundItem>> ListInboundItemsAsync(long poId, CancellationToken ct = default);
    Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken ct = default);
    Task<List<PurchaseInvoice>> ListInvoicesByPoAsync(long poId, CancellationToken ct = default);
    Task<PurchasePayable?> GetPayableAsync(long id, CancellationToken ct = default);
    Task<List<PurchasePayable>> ListPayablesAsync(long? poId, CancellationToken ct = default);
    Task AddPayableAsync(PurchasePayable payable, CancellationToken ct = default);
    Task AddPaymentAsync(PurchasePayment payment, CancellationToken ct = default);
    Task<List<PurchasePayment>> ListPaymentsAsync(long? payableId, CancellationToken ct = default);
    Task<PurchaseReturn?> GetPurchaseReturnAsync(long id, CancellationToken ct = default);
    Task<List<PurchaseReturn>> ListPurchaseReturnsAsync(CancellationToken ct = default);
    Task AddPurchaseReturnAsync(PurchaseReturn ret, CancellationToken ct = default);
    Task<decimal> GetReturnedQtyAsync(long inboundItemId, CancellationToken ct = default);
    Task<List<PurchaseInboundItem>> ListInboundItemsByInboundAsync(long inboundId, CancellationToken ct = default);
    Task<string?> GetConfigAsync(string key, CancellationToken ct = default);
    Task SetConfigAsync(string key, string value, string? remark, CancellationToken ct = default);
    Task<List<PartPriceHistoryRow>> GetPurchasePriceHistoryAsync(IReadOnlyCollection<long> partIds,
        CancellationToken ct = default);

    // 销售退货
    Task<SalesReturn?> GetSalesReturnAsync(long id, CancellationToken ct = default);
    Task<List<SalesReturn>> ListSalesReturnsAsync(CancellationToken ct = default);
    Task AddSalesReturnAsync(SalesReturn ret, CancellationToken ct = default);
    Task<StockTxn?> GetLastSaleOutTxnAsync(long soItemId, long partId, CancellationToken ct = default);

    // 批次
    Task<List<StockBatch>> ListBatchesAsync(long warehouseId, long? partId, CancellationToken ct = default);
    Task<StockBatch?> GetBatchAsync(long warehouseId, long partId, string batchNo, CancellationToken ct = default);
    Task AddBatchAsync(StockBatch batch, CancellationToken ct = default);
    Task<List<StockBatch>> ListAvailableBatchesAsync(long warehouseId, long partId, CancellationToken ct = default);

    // 调拨 / 内部结算
    Task<StockTransfer?> GetTransferAsync(long id, CancellationToken ct = default);
    Task<List<StockTransfer>> ListTransfersAsync(CancellationToken ct = default);
    Task<List<StockTransferItem>> ListInTransitItemsAsync(long toStoreId, CancellationToken ct = default);
    Task AddTransferAsync(StockTransfer transfer, CancellationToken ct = default);
    Task<InternalSettlement?> GetInternalSettlementAsync(long id, CancellationToken ct = default);
    Task<InternalSettlement?> GetInternalSettlementByTransferAsync(long transferId, CancellationToken ct = default);
    Task<List<InternalSettlement>> ListInternalSettlementsAsync(CancellationToken ct = default);
    Task AddInternalSettlementAsync(InternalSettlement settlement, CancellationToken ct = default);
    Task<Warehouse?> GetTransitWarehouseAsync(long storeId, CancellationToken ct = default);

    // 盘点
    Task<Stocktake?> GetStocktakeAsync(long id, CancellationToken ct = default);
    Task<List<Stocktake>> ListStocktakesAsync(CancellationToken ct = default);
    Task AddStocktakeAsync(Stocktake stocktake, CancellationToken ct = default);
    Task<List<Stock>> ListStocksForWarehouseAsync(long warehouseId, CancellationToken ct = default);
    Task<Warehouse?> GetWarehouseTrackedAsync(long id, CancellationToken ct = default);
    Task<List<WarehouseStoreOption>> ListAllNormalWarehousesAsync(CancellationToken ct = default);
    Task<Stock?> GetStockAnyStoreTrackedAsync(long warehouseId, long partId, CancellationToken ct = default);
    Task<Stocktake?> GetStocktakeByApprovalAsync(long approvalId, CancellationToken ct = default);

    // 审批
    Task<List<ApprovalLog>> ListApprovalsByTabAsync(string tab, long userId, string? bizType,
        CancellationToken ct = default);
    Task AddCcAsync(ApprovalCc cc, CancellationToken ct = default);
    Task<List<ApprovalCc>> ListCcAsync(long approvalId, CancellationToken ct = default);

    // 客户合并 / 价格调整
    Task<Customer?> GetCustomerTrackedAsync(long id, CancellationToken ct = default);
    Task MergeCustomerAsync(long sourceId, long targetId, CancellationToken ct = default);
    Task<Part?> GetPartTrackedAsync(long id, CancellationToken ct = default);
    Task AddPricePolicyAsync(PartPricePolicy policy, CancellationToken ct = default);

    // 审计
    Task AddAuditAsync(AuditLog log, CancellationToken ct = default);
    Task<PagedResult<AuditLogRow>> ListAuditLogsAsync(string? bizType, string? keyword, DateTime? from,
        DateTime? to, int page, int size, CancellationToken ct = default);
}
