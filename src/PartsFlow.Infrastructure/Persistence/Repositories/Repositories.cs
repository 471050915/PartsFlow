using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.Insurance;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.MemberCards;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.Rbac;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Infrastructure.Persistence.Repositories;

public class WorkOrderRepository(PartsFlowDbContext db) : IWorkOrderRepository
{
    public Task<WorkOrder?> GetWithItemsAsync(long id, CancellationToken ct = default) =>
        db.WorkOrders
            .Include(w => w.Items)
            .Include(w => w.StatusLogs)
            .FirstOrDefaultAsync(w => w.Id == id, ct);

    public Task AddAsync(WorkOrder workOrder, CancellationToken ct = default)
    {
        db.WorkOrders.Add(workOrder);
        return Task.CompletedTask;
    }

    public async Task<string> NextWoNoAsync(CancellationToken ct = default)
    {
        var prefix = "WO" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.WorkOrders.IgnoreQueryFilters()
            .Where(w => w.WoNo.StartsWith(prefix))
            .Select(w => w.WoNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : int.Parse(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }
}

public class MemberCardRepository(PartsFlowDbContext db) : IMemberCardRepository
{
    public Task<MemberCard?> GetByCardNoAsync(string cardNo, CancellationToken ct = default) =>
        db.MemberCards
            .Include(c => c.Template).ThenInclude(t => t.Items)
            .Include(c => c.Txns)
            .FirstOrDefaultAsync(c => c.CardNo == cardNo, ct);

    public Task<MemberCard?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.MemberCards
            .Include(c => c.Template).ThenInclude(t => t.Items)
            .Include(c => c.Txns)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<int> CountTodayConsumesAsync(long cardId, CancellationToken ct = default)
    {
        var todayStart = DateTime.Today;
        var tomorrow = todayStart.AddDays(1);
        return db.CardTxns.CountAsync(t => t.CardId == cardId
            && t.TxnType == CardTxnType.Consume
            && t.CreatedAt >= todayStart && t.CreatedAt < tomorrow, ct);
    }

    public Task<bool> HasConsumeWithinAsync(long cardId, TimeSpan window, CancellationToken ct = default)
    {
        var cutoff = DateTime.Now - window;
        return db.CardTxns.AnyAsync(t => t.CardId == cardId
            && t.TxnType == CardTxnType.Consume
            && t.CreatedAt >= cutoff, ct);
    }

    public Task AddAsync(MemberCard card, CancellationToken ct = default)
    {
        db.MemberCards.Add(card);
        return Task.CompletedTask;
    }

    public async Task<string> NextCardNoAsync(CancellationToken ct = default)
    {
        var maxNo = await db.MemberCards.IgnoreQueryFilters()
            .Where(c => c.CardNo.StartsWith("CARD"))
            .Select(c => c.CardNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = 1;
        if (maxNo is not null && int.TryParse(maxNo[4..], out var n)) seq = n + 1;
        return "CARD" + seq.ToString("D4");
    }
}

public class CardTemplateRepository(PartsFlowDbContext db) : ICardTemplateRepository
{
    public async Task<List<CardTemplate>> ListWithItemsAsync(bool includeInactive, CancellationToken ct = default) =>
        await db.CardTemplates
            .Include(t => t.Items)
            .Where(t => includeInactive || t.Status)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);

    public Task<CardTemplate?> GetWithItemsAsync(long id, CancellationToken ct = default) =>
        db.CardTemplates.Include(t => t.Items).FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task AddAsync(CardTemplate template, CancellationToken ct = default)
    {
        db.CardTemplates.Add(template);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsCodeAsync(string templateCode, long? exceptId, CancellationToken ct = default) =>
        db.CardTemplates.AnyAsync(t => t.TemplateCode == templateCode
            && (exceptId == null || t.Id != exceptId), ct);
}

public class MasterDataRepository(PartsFlowDbContext db) : IMasterDataRepository
{
    public Task<Supplier?> GetSupplierAsync(long id, CancellationToken ct = default) =>
        db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task AddSupplierAsync(Supplier supplier, CancellationToken ct = default)
    {
        db.Suppliers.Add(supplier);
        return Task.CompletedTask;
    }

    public Task<bool> SupplierCreditCodeExistsAsync(string creditCode, long? exceptId, CancellationToken ct = default) =>
        db.Suppliers.AnyAsync(s => s.CreditCode == creditCode && (exceptId == null || s.Id != exceptId), ct);

    public async Task<string> NextSupplierNoAsync(CancellationToken ct = default)
    {
        var maxNo = await db.Suppliers.IgnoreQueryFilters()
            .Where(s => s.SupplierNo.StartsWith("S"))
            .Select(s => s.SupplierNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = 1;
        if (maxNo is not null && int.TryParse(maxNo[1..], out var n)) seq = n + 1;
        return "S" + seq.ToString("D4");
    }

    public Task<Warehouse?> GetWarehouseAsync(long id, CancellationToken ct = default) =>
        db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct);

    public async Task<List<Warehouse>> ListWarehousesAsync(CancellationToken ct = default) =>
        await db.Warehouses.OrderByDescending(w => w.IsDefault).ThenBy(w => w.Id).ToListAsync(ct);

    public Task AddWarehouseAsync(Warehouse warehouse, CancellationToken ct = default)
    {
        db.Warehouses.Add(warehouse);
        return Task.CompletedTask;
    }

    public async Task<string> NextWarehouseCodeAsync(CancellationToken ct = default)
    {
        var maxNo = await db.Warehouses.IgnoreQueryFilters()
            .Where(w => w.WarehouseCode.StartsWith("WH"))
            .Select(w => w.WarehouseCode)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = 1;
        if (maxNo is not null && int.TryParse(maxNo[2..], out var n)) seq = n + 1;
        return "WH" + seq.ToString("D2");
    }

    public Task ClearDefaultWarehouseAsync(long? keepId, CancellationToken ct = default) =>
        db.Warehouses
            .Where(w => w.IsDefault && (keepId == null || w.Id != keepId))
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.IsDefault, false), ct);

    public async Task<List<string>> GetPartDeactivationBlocksAsync(long partId, CancellationToken ct = default)
    {
        var blocks = new List<string>();

        var stockQty = await db.Stocks.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PartId == partId && s.DeletedAt == null)
            .SumAsync(s => (decimal?)s.Qty, ct) ?? 0m;
        if (stockQty > 0) blocks.Add($"仍有库存 {stockQty:0.##}");

        var openPos = await (from i in db.PurchaseOrderItems.AsNoTracking()
                             join po in db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking() on i.PoId equals po.Id
                             where i.PartId == partId && po.DeletedAt == null
                                   && (po.Status == PoStatus.Confirmed || po.Status == PoStatus.PartialReceived)
                                   && i.ReceivedQty < i.Qty
                             select po.PoNo).Distinct().Take(3).ToListAsync(ct);
        if (openPos.Count > 0) blocks.Add($"在途采购单 {string.Join("、", openPos)}");

        var openWos = await (from i in db.WorkOrderItems.IgnoreQueryFilters().AsNoTracking()
                             join w in db.WorkOrders.IgnoreQueryFilters().AsNoTracking() on i.WoId equals w.Id
                             where i.RefId == partId && i.ItemType == WorkOrderItemType.Part
                                   && i.Status != WorkOrderItemStatus.Cancelled && i.DeletedAt == null
                                   && w.DeletedAt == null
                                   && w.Status != WorkOrderStatus.Settled && w.Status != WorkOrderStatus.Delivered
                                   && w.Status != WorkOrderStatus.Closed && w.Status != WorkOrderStatus.Cancelled
                             select w.WoNo).Distinct().Take(3).ToListAsync(ct);
        if (openWos.Count > 0) blocks.Add($"未完成工单 {string.Join("、", openWos)}");

        var openQuotes = await (from i in db.QuotationItems.IgnoreQueryFilters().AsNoTracking()
                                join q in db.Quotations.IgnoreQueryFilters().AsNoTracking() on i.QuotationId equals q.Id
                                where i.RefId == partId && i.ItemType == WorkOrderItemType.Part
                                      && i.DeletedAt == null && q.DeletedAt == null
                                      && (q.Status == QuotationStatus.Draft || q.Status == QuotationStatus.Sent
                                          || q.Status == QuotationStatus.Confirmed)
                                select q.QuoteNo).Distinct().Take(3).ToListAsync(ct);
        if (openQuotes.Count > 0) blocks.Add($"未关闭报价单 {string.Join("、", openQuotes)}");

        var openSos = await (from i in db.SalesOrderItems.IgnoreQueryFilters().AsNoTracking()
                             join so in db.SalesOrders.IgnoreQueryFilters().AsNoTracking() on i.SoId equals so.Id
                             where i.PartId == partId && i.DeletedAt == null && so.DeletedAt == null
                                   && (so.Status == SalesOrderStatus.Draft || so.Status == SalesOrderStatus.Confirmed)
                             select so.SoNo).Distinct().Take(3).ToListAsync(ct);
        if (openSos.Count > 0) blocks.Add($"未完成销售单 {string.Join("、", openSos)}");

        return blocks;
    }

    public async Task<List<string>> GetWarehouseDeactivationBlocksAsync(long warehouseId,
        CancellationToken ct = default)
    {
        var blocks = new List<string>();

        var stockQty = await db.Stocks.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.WarehouseId == warehouseId && s.DeletedAt == null)
            .SumAsync(s => (decimal?)s.Qty, ct) ?? 0m;
        if (stockQty > 0) blocks.Add($"仓库仍有库存 {stockQty:0.##}");

        var openPos = await db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(po => po.WarehouseId == warehouseId && po.DeletedAt == null
                         && (po.Status == PoStatus.Confirmed || po.Status == PoStatus.PartialReceived))
            .Select(po => po.PoNo).Distinct().Take(3).ToListAsync(ct);
        if (openPos.Count > 0) blocks.Add($"在途采购单 {string.Join("、", openPos)}");

        return blocks;
    }

    public Task<ServiceItem?> GetServiceItemAsync(long id, CancellationToken ct = default) =>
        db.ServiceItems.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<List<ServiceItem>> ListServiceItemsAsync(CancellationToken ct = default) =>
        db.ServiceItems.AsNoTracking().OrderBy(s => s.ItemCode).ToListAsync(ct);

    public Task AddServiceItemAsync(ServiceItem item, CancellationToken ct = default)
    {
        db.ServiceItems.Add(item);
        return Task.CompletedTask;
    }

    public async Task<string> NextServiceItemCodeAsync(CancellationToken ct = default)
    {
        var maxNo = await db.ServiceItems.IgnoreQueryFilters()
            .Where(s => s.ItemCode.StartsWith("SVC"))
            .Select(s => s.ItemCode)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = 1;
        if (maxNo is not null && int.TryParse(maxNo[3..], out var n)) seq = n + 1;
        return "SVC" + seq.ToString("D3");
    }

    public async Task<List<PartPricePolicy>> ListPartPricePoliciesAsync(long partId,
        CancellationToken ct = default) =>
        await db.PartPricePolicies.AsNoTracking().Where(p => p.PartId == partId)
            .OrderBy(p => p.StoreId).ThenByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id)
            .ToListAsync(ct);

    public Task<PartPricePolicy?> GetPartPricePolicyAsync(long id, CancellationToken ct = default) =>
        db.PartPricePolicies.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task AddPartPricePolicyAsync(PartPricePolicy policy, CancellationToken ct = default)
    {
        db.PartPricePolicies.Add(policy);
        return Task.CompletedTask;
    }

    public Task<bool> PartPricePolicyExistsAsync(long partId, long storeId, DateOnly effectiveFrom,
        long? exceptId, CancellationToken ct = default) =>
        db.PartPricePolicies.AnyAsync(p => p.PartId == partId && p.StoreId == storeId
            && p.EffectiveFrom == effectiveFrom && (exceptId == null || p.Id != exceptId), ct);

    public Task<Dictionary<long, EffectivePartPrice>> GetEffectivePartPricesAsync(
        IReadOnlyCollection<long> partIds, long storeId, DateOnly onDate, CancellationToken ct = default) =>
        PricingResolver.ResolvePartsAsync(db, partIds, storeId, onDate, ct);

    public async Task<List<ServiceItemStorePrice>> ListServiceItemStorePricesAsync(long serviceItemId,
        CancellationToken ct = default) =>
        await db.ServiceItemStorePrices.AsNoTracking().Where(p => p.ServiceItemId == serviceItemId)
            .OrderBy(p => p.StoreId).ToListAsync(ct);

    public Task<ServiceItemStorePrice?> GetServiceItemStorePriceAsync(long id, CancellationToken ct = default) =>
        db.ServiceItemStorePrices.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<ServiceItemStorePrice?> FindServiceItemStorePriceAsync(long serviceItemId, long storeId,
        CancellationToken ct = default) =>
        db.ServiceItemStorePrices.FirstOrDefaultAsync(p => p.ServiceItemId == serviceItemId
                                                           && p.StoreId == storeId, ct);

    public Task AddServiceItemStorePriceAsync(ServiceItemStorePrice price, CancellationToken ct = default)
    {
        db.ServiceItemStorePrices.Add(price);
        return Task.CompletedTask;
    }

    public void RemoveServiceItemStorePrice(ServiceItemStorePrice price) =>
        db.ServiceItemStorePrices.Remove(price);

    public async Task<List<EmployeeStoreRow>> ListEmployeesAsync(CancellationToken ct = default)
    {
        var users = await db.AppUsers.AsNoTracking().OrderBy(u => u.Id).ToListAsync(ct);
        var roles = await (from ur in db.UserRoles.AsNoTracking()
                           join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                           select new { ur.UserId, r.RoleCode, r.Name }).ToListAsync(ct);
        var stores = await db.Stores.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var storeNames = stores.ToDictionary(s => s.Id, s => s.Name);
        var userStores = await db.UserStores.AsNoTracking().ToListAsync(ct);

        var result = new List<EmployeeStoreRow>();
        foreach (var u in users)
        {
            var ur = roles.Where(r => r.UserId == u.Id).ToList();
            var myStores = userStores.Where(s => s.UserId == u.Id).OrderBy(s => s.StoreId).ToList();
            var primaryId = u.StoreId > 0 ? u.StoreId : myStores.FirstOrDefault()?.StoreId ?? 0;
            var managed = myStores.Select(s => new EmployeeManagedStoreRow
            {
                StoreId = s.StoreId,
                StoreName = storeNames.GetValueOrDefault(s.StoreId, $"门店#{s.StoreId}"),
                AccessLevel = s.AccessLevel,
                IsPrimary = s.StoreId == primaryId,
            }).ToList();
            if (primaryId > 0 && managed.All(m => m.StoreId != primaryId))
                managed.Insert(0, new EmployeeManagedStoreRow
                {
                    StoreId = primaryId,
                    StoreName = storeNames.GetValueOrDefault(primaryId, $"门店#{primaryId}"),
                    AccessLevel = "write",
                    IsPrimary = true,
                });
            result.Add(new EmployeeStoreRow
            {
                Id = u.Id, Username = u.Username, RealName = u.RealName, Phone = u.Phone, Status = u.Status,
                RoleCodes = string.Join(",", ur.Select(r => r.RoleCode)),
                RoleNames = string.Join("、", ur.Select(r => r.Name)),
                PrimaryStoreId = primaryId,
                PrimaryStoreName = primaryId > 0
                    ? storeNames.GetValueOrDefault(primaryId, $"门店#{primaryId}")
                    : "未设置",
                Stores = managed,
            });
        }
        return result;
    }

    public async Task<List<PartsFlow.Domain.Rbac.Store>> ListAllStoresAsync(CancellationToken ct = default) =>
        await db.Stores.AsNoTracking().OrderBy(s => s.Id).ToListAsync(ct);

    public async Task ReplaceUserStoresAsync(long userId, long primaryStoreId,
        IEnumerable<(long StoreId, string AccessLevel)> stores, CancellationToken ct = default)
    {
        var user = await db.AppUsers.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new Domain.Common.DomainException($"员工 {userId} 不存在");
        user.StoreId = primaryStoreId;

        var existing = await db.UserStores.Where(s => s.UserId == userId).ToListAsync(ct);
        var target = stores.GroupBy(s => s.StoreId).ToDictionary(g => g.Key, g => g.Last().AccessLevel);
        foreach (var row in existing)
        {
            if (target.TryGetValue(row.StoreId, out var access))
            {
                row.AccessLevel = access;
                target.Remove(row.StoreId);
            }
            else
            {
                db.UserStores.Remove(row);
            }
        }
        var now = DateTime.Now;
        foreach (var (storeId, access) in target)
            db.UserStores.Add(new UserStore
            {
                UserId = userId, StoreId = storeId, AccessLevel = access, CreatedAt = now,
            });
    }
}

public class QuotationRepository(PartsFlowDbContext db) : IQuotationRepository
{
    public Task<Quotation?> GetWithItemsAsync(long id, CancellationToken ct = default) =>
        db.Quotations.Include(q => q.Items).FirstOrDefaultAsync(q => q.Id == id, ct);

    public Task AddAsync(Quotation quotation, CancellationToken ct = default)
    {
        db.Quotations.Add(quotation);
        return Task.CompletedTask;
    }

    public async Task<string> NextQuoteNoAsync(CancellationToken ct = default)
    {
        var prefix = "QT" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.Quotations.IgnoreQueryFilters()
            .Where(q => q.QuoteNo.StartsWith(prefix))
            .Select(q => q.QuoteNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : int.Parse(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }
}

public class InsurerPriceRepository(PartsFlowDbContext db) : IInsurerPriceRepository
{
    public Task<InsurerPriceItem?> GetAsync(long id, CancellationToken ct = default) =>
        db.InsurerPrices.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<List<InsurerPriceItem>> ListAsync(long? insurerId, CancellationToken ct = default) =>
        await db.InsurerPrices.AsNoTracking()
            .Where(x => insurerId == null || x.InsurerId == insurerId)
            .OrderBy(x => x.InsurerId).ThenBy(x => x.CarLevel)
            .ThenBy(x => x.FeeType).ThenByDescending(x => x.EffectiveFrom)
            .ToListAsync(ct);

    public async Task<Dictionary<InsurerFeeType, decimal>> GetEffectiveMapAsync(long insurerId,
        string? carLevel, DateOnly onDate, CancellationToken ct = default)
    {
        var rows = await db.InsurerPrices.AsNoTracking()
            .Where(x => x.InsurerId == insurerId
                     && x.EffectiveFrom <= onDate
                     && (x.EffectiveTo == null || x.EffectiveTo >= onDate))
            .ToListAsync(ct);
        var level = string.IsNullOrWhiteSpace(carLevel) ? "all" : carLevel;
        var map = new Dictionary<InsurerFeeType, decimal>();
        foreach (var fee in rows.Select(r => r.FeeType).Distinct())
        {
            var exact = rows.Where(r => r.FeeType == fee && r.CarLevel == level)
                .OrderByDescending(r => r.EffectiveFrom).FirstOrDefault();
            var fallback = rows.Where(r => r.FeeType == fee && r.CarLevel == "all")
                .OrderByDescending(r => r.EffectiveFrom).FirstOrDefault();
            var pick = exact ?? fallback;
            if (pick is not null) map[fee] = pick.PriceValue;
        }
        return map;
    }

    public Task AddAsync(InsurerPriceItem item, CancellationToken ct = default)
    {
        db.InsurerPrices.Add(item);
        return Task.CompletedTask;
    }

    public async Task RemoveAsync(long id, CancellationToken ct = default)
    {
        var item = await db.InsurerPrices.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new Domain.Common.DomainException($"协议价 #{id} 不存在");
        item.DeletedAt = DateTime.Now;
    }
}

public class SettlementRepository(PartsFlowDbContext db) : ISettlementRepository
{
    public Task<Settlement?> GetWithPaymentsAsync(long id, CancellationToken ct = default) =>
        db.Settlements.Include(s => s.Payments).FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Settlement?> GetByBizAsync(string bizType, long bizId, CancellationToken ct = default) =>
        db.Settlements.Include(s => s.Payments)
            .Where(s => s.BizType == bizType && s.BizId == bizId && s.RedFlushedAt == null)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync(ct);

    public async Task<decimal> GetCustomerOpenCreditAsync(long customerId, CancellationToken ct = default)
    {
        var rows = await db.Settlements
            .Where(s => s.CustomerId == customerId && s.Status == SettlementStatus.Credit)
            .Select(s => new { s.Amount, Paid = s.Payments.Sum(p => p.Amount) })
            .ToListAsync(ct);
        return rows.Sum(r => r.Amount - r.Paid);
    }

    public Task AddAsync(Settlement settlement, CancellationToken ct = default)
    {
        db.Settlements.Add(settlement);
        return Task.CompletedTask;
    }

    public async Task<string> NextSettleNoAsync(CancellationToken ct = default)
    {
        var prefix = "ST" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.Settlements.IgnoreQueryFilters()
            .Where(s => s.SettleNo.StartsWith(prefix))
            .Select(s => s.SettleNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : int.Parse(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }
}

public class CustomerRepository(PartsFlowDbContext db) : ICustomerRepository
{
    public Task<Customer?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task AddAsync(Customer customer, CancellationToken ct = default)
    {
        db.Customers.Add(customer);
        return Task.CompletedTask;
    }

    public async Task<string> NextCustomerNoAsync(CancellationToken ct = default)
    {
        var maxNo = await db.Customers.IgnoreQueryFilters()
            .Where(c => c.CustomerNo.StartsWith("C"))
            .Select(c => c.CustomerNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = 1;
        if (maxNo is not null && int.TryParse(maxNo[1..], out var n)) seq = n + 1;
        return "C" + seq.ToString("D4");
    }
}

public class VehicleRepository(PartsFlowDbContext db) : IVehicleRepository
{
    public Task<Vehicle?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, ct);

    public Task AddAsync(Vehicle vehicle, CancellationToken ct = default)
    {
        db.Vehicles.Add(vehicle);
        return Task.CompletedTask;
    }
}

public class PartRepository(PartsFlowDbContext db) : IPartRepository
{
    public Task<Part?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Parts.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task AddAsync(Part part, CancellationToken ct = default)
    {
        db.Parts.Add(part);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsPartNoAsync(string partNo, long? exceptId, CancellationToken ct = default) =>
        db.Parts.AnyAsync(p => p.PartNo == partNo && (exceptId == null || p.Id != exceptId), ct);
}

public class PurchaseOrderRepository(PartsFlowDbContext db) : IPurchaseOrderRepository
{
    public Task<PurchaseOrder?> GetWithItemsAsync(long id, CancellationToken ct = default) =>
        db.PurchaseOrders.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task AddAsync(PurchaseOrder po, CancellationToken ct = default)
    {
        db.PurchaseOrders.Add(po);
        return Task.CompletedTask;
    }

    public async Task<string> NextPoNoAsync(CancellationToken ct = default)
    {
        var prefix = "PO" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.PurchaseOrders.IgnoreQueryFilters()
            .Where(p => p.PoNo.StartsWith(prefix))
            .Select(p => p.PoNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : int.Parse(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }
}

public class StockRepository(PartsFlowDbContext db) : IStockRepository
{    public Task<Stock?> GetAsync(long warehouseId, long partId, CancellationToken ct = default)
    {
        // 同请求内新建未保存的库存行也要能查到，避免重复插入
        var local = db.Stocks.Local.FirstOrDefault(s => s.WarehouseId == warehouseId && s.PartId == partId);
        return local is not null
            ? Task.FromResult<Stock?>(local)
            : db.Stocks.FirstOrDefaultAsync(s => s.WarehouseId == warehouseId && s.PartId == partId, ct);
    }

    public async Task<List<StockRow>> GetByPartAsync(long partId, CancellationToken ct = default) =>
        await (from s in db.Stocks
               join w in db.Warehouses on s.WarehouseId equals w.Id
               where s.PartId == partId
               select new StockRow(s.WarehouseId, w.Name, s.Qty, s.LockedQty,
                   s.Qty - s.LockedQty, s.CostAmount,
                   s.Qty > 0 ? Math.Round(s.CostAmount / s.Qty, 4) : 0m))
            .ToListAsync(ct);

    public Task<long?> GetDefaultWarehouseIdAsync(CancellationToken ct = default) =>
        db.Warehouses.Where(w => w.IsDefault && w.Status)
            .Select(w => (long?)w.Id)
            .FirstOrDefaultAsync(ct);

    public Task AddAsync(Stock stock, CancellationToken ct = default)
    {
        db.Stocks.Add(stock);
        return Task.CompletedTask;
    }

    public Task AddTxnAsync(StockTxn txn, CancellationToken ct = default)
    {
        db.StockTxns.Add(txn);
        return Task.CompletedTask;
    }

    public Task<StockTxn?> GetLastIssueTxnAsync(long refItemId, string? serialNo, CancellationToken ct = default) =>
        db.StockTxns
            .Where(t => t.TxnType == StockTxnType.WoIssue && t.RefItemId == refItemId
                        && (serialNo == null || t.SerialNo == serialNo))
            .OrderByDescending(t => t.Id)
            .FirstOrDefaultAsync(ct);

    public Task<PartSerial?> GetSerialAsync(long partId, string serialNo, CancellationToken ct = default) =>
        db.PartSerials.FirstOrDefaultAsync(s => s.PartId == partId && s.SerialNo == serialNo, ct);

    public Task AddSerialAsync(PartSerial serial, CancellationToken ct = default)
    {
        db.PartSerials.Add(serial);
        return Task.CompletedTask;
    }
}

public class ApprovalRepository(PartsFlowDbContext db) : IApprovalRepository
{
    public Task<ApprovalLog?> GetAsync(long id, CancellationToken ct = default) =>
        db.Approvals.FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<ApprovalLog?> GetConsumableAsync(string bizType, long bizId, CancellationToken ct = default) =>
        db.Approvals
            .Where(a => a.BizType == bizType && a.BizId == bizId
                     && a.Status == ApprovalStatus.Approved && a.ConsumedAt == null)
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync(ct);

    public Task<bool> HasPendingAsync(string bizType, long bizId, CancellationToken ct = default) =>
        db.Approvals.AnyAsync(a => a.BizType == bizType && a.BizId == bizId
                                && a.Status == ApprovalStatus.Pending, ct);

    public async Task<List<ApprovalLog>> ListPendingAsync(string? bizType, CancellationToken ct = default) =>
        await db.Approvals
            .Where(a => a.Status == ApprovalStatus.Pending && (bizType == null || a.BizType == bizType))
            .OrderBy(a => a.Id)
            .ToListAsync(ct);

    public async Task<List<string>> GetUserRoleCodesAsync(long userId, CancellationToken ct = default) =>
        await (from ur in db.UserRoles
               join r in db.Roles on ur.RoleId equals r.Id
               where ur.UserId == userId
               select r.RoleCode)
            .ToListAsync(ct);

    public Task AddAsync(ApprovalLog log, CancellationToken ct = default)
    {
        db.Approvals.Add(log);
        return Task.CompletedTask;
    }
}

public class SalesOrderRepository(PartsFlowDbContext db) : ISalesOrderRepository
{
    public Task<Domain.SalesOrders.SalesOrder?> GetWithItemsAsync(long id, CancellationToken ct = default) =>
        db.SalesOrders.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task AddAsync(Domain.SalesOrders.SalesOrder so, CancellationToken ct = default)
    {
        db.SalesOrders.Add(so);
        return Task.CompletedTask;
    }

    public async Task<string> NextSoNoAsync(CancellationToken ct = default)
    {
        var prefix = "SO" + DateTime.Now.ToString("yyyyMMdd");
        var maxNo = await db.SalesOrders.IgnoreQueryFilters()
            .Where(s => s.SoNo.StartsWith(prefix))
            .Select(s => s.SoNo)
            .OrderByDescending(n => n)
            .FirstOrDefaultAsync(ct);
        var seq = maxNo is null ? 1 : int.Parse(maxNo[prefix.Length..]) + 1;
        return prefix + seq.ToString("D3");
    }
}

public class ReportRepository(PartsFlowDbContext db, IStoreContext store) : IReportRepository
{
    public async Task<List<DailyRevenueRow>> DailyRevenueAsync(DateOnly from, DateOnly to,
        CancellationToken ct = default)
    {
        var storeId = store.StoreId;
        return await db.Database.SqlQuery<DailyRevenueRow>(
                $"""
                SELECT day, pay_method, amount, pay_count
                FROM v_daily_revenue
                WHERE day BETWEEN {from} AND {to} AND store_id = {storeId}
                ORDER BY day DESC, pay_method
                """)
            .ToListAsync(ct);
    }

    public async Task<List<TechPerfRow>> TechPerformanceAsync(DateOnly from, DateOnly to, long? techId,
        CancellationToken ct = default)
    {
        var storeId = store.StoreId;
        if (techId is long tid)
            return await db.Database.SqlQuery<TechPerfRow>(
                    $"""
                    SELECT tech_id, tech_name,
                           CAST(SUM(wo_count) AS SIGNED) AS wo_count, SUM(labor_amount) AS labor_amount
                    FROM v_tech_performance
                    WHERE wo_day BETWEEN {from} AND {to} AND store_id = {storeId} AND tech_id = {tid}
                    GROUP BY tech_id, tech_name ORDER BY labor_amount DESC
                    """)
                .ToListAsync(ct);
        return await db.Database.SqlQuery<TechPerfRow>(
                $"""
                SELECT tech_id, tech_name,
                       CAST(SUM(wo_count) AS SIGNED) AS wo_count, SUM(labor_amount) AS labor_amount
                FROM v_tech_performance
                WHERE wo_day BETWEEN {from} AND {to} AND store_id = {storeId}
                GROUP BY tech_id, tech_name ORDER BY labor_amount DESC
                """)
            .ToListAsync(ct);
    }

    public async Task<List<SlowMovingRow>> SlowMovingAsync(int days, CancellationToken ct = default)
    {
        var storeId = store.StoreId;
        return await db.Database.SqlQuery<SlowMovingRow>(
                $"""
                SELECT part_id, part_no, part_name, warehouse_id, warehouse_name, qty,
                       cost_amount, last_out_at, idle_days
                FROM v_stock_slow_moving
                WHERE idle_days >= {days} AND store_id = {storeId}
                ORDER BY idle_days DESC, qty DESC
                """)
            .ToListAsync(ct);
    }

    public async Task<List<CustomerRankRow>> CustomerRankingAsync(DateOnly from, DateOnly to, int top, long? saId,
        CancellationToken ct = default)
    {
        var storeId = store.StoreId;
        var toExclusive = to.AddDays(1);
        if (saId is long sid)
            return await db.Database.SqlQuery<CustomerRankRow>(
                    $"""
                    SELECT customer_id, customer_no, customer_name,
                           CAST(COUNT(*) AS SIGNED) AS settle_count,
                           SUM(paid_amount) AS paid_total, MAX(last_paid_at) AS last_paid_at
                    FROM v_customer_consumption
                    WHERE last_paid_at >= {from} AND last_paid_at < {toExclusive} AND store_id = {storeId}
                      AND settlement_id IN (
                          SELECT s.id FROM settlement s
                          JOIN work_order w ON w.id = s.biz_id AND s.biz_type = 'work_order'
                          WHERE w.sa_id = {sid} AND w.store_id = {storeId} AND s.deleted_at IS NULL)
                    GROUP BY customer_id, customer_no, customer_name ORDER BY paid_total DESC LIMIT {top}
                    """)
                .ToListAsync(ct);
        return await db.Database.SqlQuery<CustomerRankRow>(
                $"""
                SELECT customer_id, customer_no, customer_name,
                       CAST(COUNT(*) AS SIGNED) AS settle_count,
                       SUM(paid_amount) AS paid_total, MAX(last_paid_at) AS last_paid_at
                FROM v_customer_consumption
                WHERE last_paid_at >= {from} AND last_paid_at < {toExclusive} AND store_id = {storeId}
                GROUP BY customer_id, customer_no, customer_name ORDER BY paid_total DESC LIMIT {top}
                """)
            .ToListAsync(ct);
    }
}

public class SearchRepository(PartsFlowDbContext db, IStoreContext store) : ISearchRepository
{
    private static void NormalizePaging(ref int page, ref int size)
    {
        if (page < 1) page = 1;
        if (size is < 1 or > 100) size = 20;
    }

    private static string Snake(Enum e) =>
        System.Text.RegularExpressions.Regex
            .Replace(e.ToString(), "(?<=[a-z0-9])(?=[A-Z])", "_").ToLowerInvariant();

    private static bool TryEnum<T>(string? dbValue, out T value) where T : struct, Enum
    {
        value = default;
        if (string.IsNullOrWhiteSpace(dbValue)) return false;
        var pascal = string.Concat(dbValue.Split('_')
            .Where(s => s.Length > 0)
            .Select(s => char.ToUpper(s[0]) + s[1..]));
        return Enum.TryParse(pascal, true, out value);
    }

    public async Task<PagedResult<PartSearchRow>> SearchPartsAsync(string? keyword, int page, int size,
        CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.Parts.AsNoTracking().Where(p => p.IsActive);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(p => p.PartNo.Contains(k) || p.Name.Contains(k)
                || (p.Alias != null && p.Alias.Contains(k))
                || (p.PinyinCode != null && p.PinyinCode.Contains(k))
                || (p.Barcode != null && p.Barcode.Contains(k))
                || db.PartCodes.Any(c => c.PartId == p.Id && c.Code.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(p => p.PartNo)
            .Skip((page - 1) * size).Take(size)
            .Select(p => new PartSearchRow
            {
                Id = p.Id, PartNo = p.PartNo, Name = p.Name, PinyinCode = p.PinyinCode, Brand = p.Brand,
                Spec = p.Spec, Unit = p.Unit, QualityGrade = p.QualityGrade, SerialManaged = p.SerialManaged,
                RetailPrice = p.RetailPrice, MemberPrice = p.MemberPrice, WholesalePrice = p.WholesalePrice,
                PurchasePrice = p.PurchasePrice,
                StockQty = db.Stocks.Where(s => s.PartId == p.Id)
                    .Sum(s => (decimal?)(s.Qty - s.LockedQty)) ?? 0m,
            })
            .ToListAsync(ct);
        var priceMap = await PricingResolver.ResolvePartsAsync(db, rows.Select(r => r.Id).ToList(),
            store.StoreId, DateOnly.FromDateTime(DateTime.Today), ct);
        foreach (var row in rows)
        {
            if (!priceMap.TryGetValue(row.Id, out var price)) continue;
            row.RetailPrice = price.RetailPrice;
            row.WholesalePrice = price.WholesalePrice;
            row.MemberPrice = price.MemberPrice;
            row.MinSalePrice = price.MinSalePrice;
        }
        return new PagedResult<PartSearchRow>(total, rows);
    }

    public async Task<PagedResult<CustomerSearchRow>> SearchCustomersAsync(string? keyword, int page, int size,
        CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(c => c.CustomerNo.Contains(k) || c.Name.Contains(k) || c.Phone.Contains(k));
        }
        var total = await q.CountAsync(ct);
        var entities = await q.OrderBy(c => c.CustomerNo)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);
        var rows = entities.Select(c => new CustomerSearchRow
        {
            Id = c.Id, CustomerNo = c.CustomerNo, Name = c.Name, Phone = c.Phone,
            CustType = Snake(c.CustType), CreditLimit = c.CreditLimit,
        }).ToList();
        return new PagedResult<CustomerSearchRow>(total, rows);
    }

    public async Task<PagedResult<VehicleSearchRow>> SearchVehiclesAsync(long? customerId, string? keyword,
        int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = from v in db.Vehicles.AsNoTracking()
                join c in db.Customers on v.CustomerId equals c.Id
                select new { v, CustomerName = c.Name };
        if (customerId.HasValue)
            q = q.Where(x => x.v.CustomerId == customerId.Value);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.v.PlateNo.Contains(k)
                || (x.v.Vin != null && x.v.Vin.Contains(k))
                || (x.v.Brand != null && x.v.Brand.Contains(k))
                || (x.v.Series != null && x.v.Series.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(x => x.v.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new VehicleSearchRow
            {
                Id = x.v.Id, CustomerId = x.v.CustomerId, CustomerName = x.CustomerName,
                PlateNo = x.v.PlateNo, Brand = x.v.Brand, Series = x.v.Series,
                ModelYear = x.v.ModelYear, Vin = x.v.Vin, CarType = x.v.CarType, CarLevel = x.v.CarLevel,
            })
            .ToListAsync(ct);
        return new PagedResult<VehicleSearchRow>(total, rows);
    }

    public async Task<VehicleSearchRow?> GetVehicleAsync(long id, CancellationToken ct = default) =>
        await (from v in db.Vehicles.AsNoTracking()
               join c in db.Customers on v.CustomerId equals c.Id
               where v.Id == id
               select new VehicleSearchRow
               {
                   Id = v.Id, CustomerId = v.CustomerId, CustomerName = c.Name, PlateNo = v.PlateNo,
                   Brand = v.Brand, Series = v.Series, ModelYear = v.ModelYear, Vin = v.Vin,
                   CarType = v.CarType, CarLevel = v.CarLevel,
               }).FirstOrDefaultAsync(ct);

    public async Task<PagedResult<WorkOrderListRow>> ListWorkOrdersAsync(string? status, string? keyword,
        int page, int size, long? techId, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.WorkOrders.AsNoTracking();
        if (TryEnum<WorkOrderStatus>(status, out var st))
            q = q.Where(w => w.Status == st);
        if (techId is long tid)
            q = q.Where(w => w.MainTechId == tid
                || db.WorkOrderItems.Any(i => i.WoId == w.Id && i.TechId == tid));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(w => w.WoNo.Contains(k)
                || db.Customers.Any(c => c.Id == w.CustomerId && c.Name.Contains(k))
                || db.Vehicles.Any(v => v.Id == w.VehicleId && v.PlateNo.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(w => w.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(w => new
            {
                w.Id, w.WoNo, w.WoType, w.Status, w.IntakeMileage, w.SettlementId, w.CreatedAt, w.DiscountAmount,
                CustomerName = db.Customers.Where(c => c.Id == w.CustomerId).Select(c => c.Name).FirstOrDefault(),
                PlateNo = db.Vehicles.Where(v => v.Id == w.VehicleId).Select(v => v.PlateNo).FirstOrDefault(),
                Brand = db.Vehicles.Where(v => v.Id == w.VehicleId).Select(v => v.Brand).FirstOrDefault(),
                Series = db.Vehicles.Where(v => v.Id == w.VehicleId).Select(v => v.Series).FirstOrDefault(),
                GrossAmount = db.WorkOrderItems
                    .Where(i => i.WoId == w.Id && i.Status != WorkOrderItemStatus.Cancelled)
                    .Sum(i => (decimal?)(i.Qty * i.UnitPrice * i.DiscountRate / 100m)) ?? 0m,
            })
            .ToListAsync(ct);
        var rows = raw.Select(w => new WorkOrderListRow
        {
            Id = w.Id, WoNo = w.WoNo, WoType = Snake(w.WoType), Status = Snake(w.Status),
            CustomerName = w.CustomerName ?? "", PlateNo = w.PlateNo ?? "",
            Brand = w.Brand, Series = w.Series, IntakeMileage = w.IntakeMileage,
            GrossAmount = Math.Round(w.GrossAmount, 2),
            TotalAmount = Math.Round(w.GrossAmount - w.DiscountAmount, 2),
            SettlementId = w.SettlementId, CreatedAt = w.CreatedAt,
        }).ToList();
        return new PagedResult<WorkOrderListRow>(total, rows);
    }

    public async Task<PagedResult<QuotationListRow>> ListQuotationsAsync(string? status, string? keyword,
        int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.Quotations.AsNoTracking();
        if (TryEnum<QuotationStatus>(status, out var st))
            q = q.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.QuoteNo.Contains(k)
                || db.Customers.Any(c => c.Id == x.CustomerId && c.Name.Contains(k))
                || db.Vehicles.Any(v => v.Id == x.VehicleId && v.PlateNo.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new
            {
                x.Id, x.QuoteNo, x.Status, x.ValidUntil, x.WoId, x.CreatedAt,
                CustomerName = db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.Name).FirstOrDefault(),
                PlateNo = db.Vehicles.Where(v => v.Id == x.VehicleId).Select(v => v.PlateNo).FirstOrDefault(),
                TotalAmount = db.QuotationItems
                    .Where(i => i.QuotationId == x.Id)
                    .Sum(i => (decimal?)(i.Qty * i.UnitPrice * i.DiscountRate / 100m)) ?? 0m,
            })
            .ToListAsync(ct);
        var rows = raw.Select(x => new QuotationListRow
        {
            Id = x.Id, QuoteNo = x.QuoteNo, Status = Snake(x.Status),
            CustomerName = x.CustomerName ?? "", PlateNo = x.PlateNo ?? "",
            TotalAmount = Math.Round(x.TotalAmount, 2), ValidUntil = x.ValidUntil,
            WoId = x.WoId, CreatedAt = x.CreatedAt,
        }).ToList();
        return new PagedResult<QuotationListRow>(total, rows);
    }

    public async Task<PagedResult<SettlementListRow>> ListSettlementsAsync(string? status, string? keyword,
        int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.Settlements.AsNoTracking();
        if (TryEnum<SettlementStatus>(status, out var st))
            q = q.Where(s => s.Status == st);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(s => s.SettleNo.Contains(k)
                || db.Customers.Any(c => c.Id == s.CustomerId && c.Name.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(s => s.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(s => new
            {
                s.Id, s.SettleNo, s.Status, s.BizType, s.BizId, s.Amount, s.CreatedAt,
                CustomerName = db.Customers.Where(c => c.Id == s.CustomerId).Select(c => c.Name).FirstOrDefault(),
                PaidAmount = s.Payments.Sum(p => (decimal?)p.Amount) ?? 0m,
            })
            .ToListAsync(ct);
        var rows = raw.Select(s => new SettlementListRow
        {
            Id = s.Id, SettleNo = s.SettleNo, Status = Snake(s.Status), BizType = s.BizType,
            BizId = s.BizId, CustomerName = s.CustomerName ?? "", Amount = s.Amount,
            PaidAmount = Math.Round(s.PaidAmount, 2), CreatedAt = s.CreatedAt,
        }).ToList();
        return new PagedResult<SettlementListRow>(total, rows);
    }

    public async Task<List<UserOptionRow>> ListUsersAsync(string? roleCode, CancellationToken ct = default)
    {
        var q = from u in db.AppUsers
                join ur in db.UserRoles on u.Id equals ur.UserId
                join r in db.Roles on ur.RoleId equals r.Id
                where u.Status && (roleCode == null || r.RoleCode == roleCode)
                select new UserOptionRow { Id = u.Id, Username = u.Username, RealName = u.RealName };
        return await q.Distinct().OrderBy(u => u.Id).ToListAsync(ct);
    }

    public async Task<PagedResult<SupplierRow>> ListSuppliersAsync(string? keyword, int page, int size,
        CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.Suppliers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(s => s.SupplierNo.Contains(k) || s.Name.Contains(k)
                || (s.CreditCode != null && s.CreditCode.Contains(k))
                || (s.Contact != null && s.Contact.Contains(k))
                || (s.Phone != null && s.Phone.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(s => s.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(s => new SupplierRow
            {
                Id = s.Id, SupplierNo = s.SupplierNo, Name = s.Name, CreditCode = s.CreditCode,
                Contact = s.Contact,
                Phone = s.Phone, Addr = s.Addr, SettleType = s.SettleType,
                CreditPeriodDays = s.CreditPeriodDays, Remark = s.Remark,
            })
            .ToListAsync(ct);
        return new PagedResult<SupplierRow>(total, rows);
    }

    public async Task<List<WarehouseRow>> ListWarehousesAsync(CancellationToken ct = default) =>
        await db.Warehouses.AsNoTracking()
            .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Id)
            .Select(w => new WarehouseRow
            {
                Id = w.Id, WarehouseCode = w.WarehouseCode, Name = w.Name, Addr = w.Addr,
                IsDefault = w.IsDefault, Status = w.Status,
            })
            .ToListAsync(ct);

    public async Task<PagedResult<ServiceItemRow>> ListServiceItemsAsync(string? keyword, int page, int size,
        CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.ServiceItems.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(s => s.ItemCode.Contains(k) || s.Name.Contains(k));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(s => s.ItemCode)
            .Skip((page - 1) * size).Take(size)
            .Select(s => new ServiceItemRow
            {
                Id = s.Id, ItemCode = s.ItemCode, Name = s.Name,
                StdHours = s.StdHours, HourPrice = s.HourPrice, BaseHourPrice = s.HourPrice,
                NeedQc = s.NeedQc,
            })
            .ToListAsync(ct);
        if (rows.Count > 0)
        {
            var ids = rows.Select(r => r.Id).ToList();
            var overrides = await db.ServiceItemStorePrices.AsNoTracking()
                .Where(p => ids.Contains(p.ServiceItemId) && p.StoreId == store.StoreId)
                .ToDictionaryAsync(p => p.ServiceItemId, p => p.HourPrice, ct);
            foreach (var row in rows)
                if (overrides.TryGetValue(row.Id, out var hourPrice)) row.HourPrice = hourPrice;
        }
        return new PagedResult<ServiceItemRow>(total, rows);
    }

    public async Task<PagedResult<StockListRow>> ListStocksAsync(long? warehouseId, string? keyword,
        bool onlyInStock, int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = from s in db.Stocks.AsNoTracking()
                join p in db.Parts on s.PartId equals p.Id
                join w in db.Warehouses on s.WarehouseId equals w.Id
                where p.IsActive
                select new { s, p, w };
        if (warehouseId.HasValue) q = q.Where(x => x.s.WarehouseId == warehouseId.Value);
        if (onlyInStock) q = q.Where(x => x.s.Qty > 0);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.p.PartNo.Contains(k) || x.p.Name.Contains(k)
                || (x.p.PinyinCode != null && x.p.PinyinCode.Contains(k))
                || (x.p.Barcode != null && x.p.Barcode.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderBy(x => x.p.PartNo).ThenBy(x => x.w.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new
            {
                x.s, x.p, x.w,
                Available = x.s.Qty - x.s.LockedQty,
                AvgCost = x.s.Qty > 0 ? Math.Round(x.s.CostAmount / x.s.Qty, 4) : 0m,
            })
            .ToListAsync(ct);
        var inTransitMap = new Dictionary<(long WarehouseId, long PartId), decimal>();
        var storeId = store.StoreId;
        var inTransitRaw = await (from it in db.StockTransferItems.IgnoreQueryFilters().AsNoTracking()
                                  join t in db.StockTransfers.IgnoreQueryFilters().AsNoTracking()
                                      on it.TransferId equals t.Id
                                  where t.ToStoreId == storeId && t.Status == TransferStatus.InTransit
                                        && it.DeletedAt == null && t.DeletedAt == null
                                  select new { t.ToWarehouseId, it.PartId, it.Qty }).ToListAsync(ct);
        foreach (var x in inTransitRaw)
        {
            var key = (x.ToWarehouseId, x.PartId);
            inTransitMap[key] = inTransitMap.GetValueOrDefault(key) + x.Qty;
        }
        var rows = raw.Select(x => new StockListRow
        {
            PartId = x.p.Id, PartNo = x.p.PartNo, Name = x.p.Name, Brand = x.p.Brand, Spec = x.p.Spec,
            Unit = x.p.Unit, WarehouseId = x.w.Id, WarehouseName = x.w.Name,
            Qty = x.s.Qty, LockedQty = x.s.LockedQty, Available = x.Available,
            CostAmount = x.s.CostAmount, AvgCost = x.AvgCost,
            InTransitQty = inTransitMap.GetValueOrDefault((x.w.Id, x.p.Id)),
        }).ToList();
        return new PagedResult<StockListRow>(total, rows);
    }

    public async Task<PagedResult<StockTxnRow>> ListStockTxnsAsync(long? warehouseId, string? txnType,
        string? keyword, DateOnly? from, DateOnly? to, int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = from t in db.StockTxns.AsNoTracking()
                join p in db.Parts on t.PartId equals p.Id
                join w in db.Warehouses on t.WarehouseId equals w.Id
                join u in db.AppUsers on t.OperatorId equals u.Id into us
                from u in us.DefaultIfEmpty()
                select new { t, p, w, OperatorName = u != null ? u.RealName : "" };
        if (warehouseId.HasValue) q = q.Where(x => x.t.WarehouseId == warehouseId.Value);
        if (TryEnum<StockTxnType>(txnType, out var tt)) q = q.Where(x => x.t.TxnType == tt);
        if (from.HasValue)
        {
            var fromDt = from.Value.ToDateTime(TimeOnly.MinValue);
            q = q.Where(x => x.t.CreatedAt >= fromDt);
        }
        if (to.HasValue)
        {
            var toDt = to.Value.ToDateTime(TimeOnly.MinValue).AddDays(1);
            q = q.Where(x => x.t.CreatedAt < toDt);
        }
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.p.PartNo.Contains(k) || x.p.Name.Contains(k)
                || (x.t.SerialNo != null && x.t.SerialNo.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.t.Id)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);
        var rows = raw.Select(x => new StockTxnRow
        {
            Id = x.t.Id, TxnType = Snake(x.t.TxnType), PartId = x.p.Id, PartNo = x.p.PartNo,
            PartName = x.p.Name, WarehouseName = x.w.Name, QtyChange = x.t.QtyChange,
            CostPrice = x.t.CostPrice, CostAmount = Math.Round(Math.Abs(x.t.QtyChange) * x.t.CostPrice, 2),
            BizType = x.t.BizType, BizId = x.t.BizId, SerialNo = x.t.SerialNo,
            OperatorName = x.OperatorName, Remark = x.t.Remark, CreatedAt = x.t.CreatedAt,
        }).ToList();
        return new PagedResult<StockTxnRow>(total, rows);
    }

    public async Task<List<SerialOptionRow>> ListInStockSerialsAsync(long partId, long? warehouseId,
        CancellationToken ct = default)
    {
        var q = db.PartSerials.AsNoTracking()
            .Where(s => s.PartId == partId && s.Status == SerialStatus.InStock);
        if (warehouseId.HasValue) q = q.Where(s => s.WarehouseId == warehouseId.Value);
        return await q.OrderBy(s => s.Id)
            .Select(s => new SerialOptionRow
            {
                Id = s.Id, SerialNo = s.SerialNo, CostPrice = s.CostPrice, CreatedAt = s.CreatedAt,
            })
            .ToListAsync(ct);
    }

    public async Task<PagedResult<CardListRow>> ListCardsAsync(string? status, string? keyword,
        int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = from c in db.MemberCards.AsNoTracking()
                join t in db.CardTemplates on c.TemplateId equals t.Id
                join cu in db.Customers on c.CustomerId equals cu.Id
                select new { c, t, CustomerName = cu.Name };
        if (TryEnum<CardStatus>(status, out var st)) q = q.Where(x => x.c.Status == st);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.c.CardNo.Contains(k) || x.CustomerName.Contains(k)
                || db.Customers.Any(cu => cu.Id == x.c.CustomerId && cu.Phone.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.c.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new
            {
                x.c, x.t, x.CustomerName,
                Principal = db.CardTxns.Where(t => t.CardId == x.c.Id)
                    .Sum(t => (decimal?)t.AmountPrincipal) ?? 0m,
                Gift = db.CardTxns.Where(t => t.CardId == x.c.Id)
                    .Sum(t => (decimal?)t.AmountGift) ?? 0m,
                TimesChange = db.CardTxns.Where(t => t.CardId == x.c.Id)
                    .Sum(t => (int?)t.TimesChange) ?? 0,
            })
            .ToListAsync(ct);
        var rows = raw.Select(x => new CardListRow
        {
            Id = x.c.Id, CardNo = x.c.CardNo, TemplateId = x.t.Id, TemplateName = x.t.Name,
            CardType = Snake(x.t.CardType), CustomerId = x.c.CustomerId, CustomerName = x.CustomerName,
            Status = Snake(x.c.Status), PrincipalBalance = x.Principal, GiftBalance = x.Gift,
            RemainTimes = x.t.CardType is CardType.Times or CardType.Period
                ? (x.t.TotalTimes ?? 0) + x.TimesChange
                : null,
            ExpireAt = x.c.ExpireAt, SoldAt = x.c.SoldAt,
        }).ToList();
        return new PagedResult<CardListRow>(total, rows);
    }

    public async Task<List<CardTemplateRow>> ListCardTemplatesAsync(bool includeInactive,
        CancellationToken ct = default)
    {
        var serviceNames = await db.ServiceItems.AsNoTracking()
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);
        var list = await db.CardTemplates.AsNoTracking()
            .Include(t => t.Items)
            .Where(t => includeInactive || t.Status)
            .OrderBy(t => t.Id)
            .ToListAsync(ct);
        return list.Select(t => new CardTemplateRow
        {
            Id = t.Id, TemplateCode = t.TemplateCode, Name = t.Name, CardType = Snake(t.CardType),
            SalePrice = t.SalePrice, ValidMonths = t.ValidMonths, TotalTimes = t.TotalTimes,
            DailyLimit = t.DailyLimit, GiftAmount = t.GiftAmount, DiscountRate = t.DiscountRate,
            Status = t.Status,
            Items = t.Items.Select(i => new CardTemplateItemRow
            {
                ServiceItemId = i.ServiceItemId,
                ServiceItemName = serviceNames.GetValueOrDefault(i.ServiceItemId, $"#{i.ServiceItemId}"),
                Times = i.Times, TimesCost = i.TimesCost, MaterialSpec = i.MaterialSpec,
            }).ToList(),
        }).ToList();
    }

    public async Task<PagedResult<PurchaseOrderListRow>> ListPurchaseOrdersAsync(string? status,
        string? keyword, int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = from po in db.PurchaseOrders.AsNoTracking()
                join s in db.Suppliers on po.SupplierId equals s.Id
                join w in db.Warehouses on po.WarehouseId equals w.Id
                select new { po, s, w };
        if (TryEnum<PoStatus>(status, out var st)) q = q.Where(x => x.po.Status == st);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.po.PoNo.Contains(k) || x.s.Name.Contains(k));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.po.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new
            {
                x.po, SupplierName = x.s.Name, x.w.Name,
                OrderAmount = db.PurchaseOrderItems.Where(i => i.PoId == x.po.Id)
                    .Sum(i => (decimal?)(i.Qty * i.UnitPrice)) ?? 0m,
                ReceivedAmount = db.PurchaseOrderItems.Where(i => i.PoId == x.po.Id)
                    .Sum(i => (decimal?)(i.ReceivedQty * i.UnitPrice)) ?? 0m,
            })
            .ToListAsync(ct);
        var rows = raw.Select(x => new PurchaseOrderListRow
        {
            Id = x.po.Id, PoNo = x.po.PoNo, SupplierId = x.po.SupplierId, SupplierName = x.SupplierName,
            WarehouseId = x.po.WarehouseId, WarehouseName = x.Name, Status = Snake(x.po.Status),
            OrderDate = x.po.OrderDate, ExpectedAt = x.po.ExpectedAt,
            OrderAmount = Math.Round(x.OrderAmount, 2), ReceivedAmount = Math.Round(x.ReceivedAmount, 2),
            CreatedAt = x.po.CreatedAt,
        }).ToList();
        return new PagedResult<PurchaseOrderListRow>(total, rows);
    }

    public async Task<PagedResult<SalesOrderListRow>> ListSalesOrdersAsync(string? status,
        string? keyword, int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = from so in db.SalesOrders.AsNoTracking()
                join cu in db.Customers on so.CustomerId equals cu.Id
                join w in db.Warehouses on so.WarehouseId equals w.Id
                select new { so, cu, w };
        if (TryEnum<SalesOrderStatus>(status, out var st)) q = q.Where(x => x.so.Status == st);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(x => x.so.SoNo.Contains(k) || x.cu.Name.Contains(k));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(x => x.so.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new
            {
                x.so, CustomerName = x.cu.Name, x.w.Name,
                Gross = db.SalesOrderItems.Where(i => i.SoId == x.so.Id)
                    .Sum(i => (decimal?)(i.Qty * i.UnitPrice * i.DiscountRate / 100m)) ?? 0m,
                ItemCount = db.SalesOrderItems.Count(i => i.SoId == x.so.Id),
            })
            .ToListAsync(ct);
        var rows = raw.Select(x => new SalesOrderListRow
        {
            Id = x.so.Id, SoNo = x.so.SoNo, SoType = Snake(x.so.SoType), CustomerId = x.so.CustomerId,
            CustomerName = x.CustomerName, WarehouseId = x.so.WarehouseId, WarehouseName = x.Name,
            Status = Snake(x.so.Status), TotalAmount = Math.Round(x.Gross - x.so.DiscountAmount, 2),
            ItemCount = x.ItemCount, SettlementId = x.so.SettlementId, CreatedAt = x.so.CreatedAt,
        }).ToList();
        return new PagedResult<SalesOrderListRow>(total, rows);
    }

    public async Task<List<InsurerOptionRow>> ListInsurersAsync(CancellationToken ct = default) =>
        await db.Customers.AsNoTracking()
            .Where(c => c.CustType == CustomerType.Insurer)
            .OrderBy(c => c.CustomerNo)
            .Select(c => new InsurerOptionRow
            {
                Id = c.Id, CustomerNo = c.CustomerNo, Name = c.Name, Phone = c.Phone,
            })
            .ToListAsync(ct);

    public async Task<PagedResult<InsuranceClaimRow>> ListInsuranceClaimsAsync(string? status,
        string? keyword, int page, int size, CancellationToken ct = default)
    {
        NormalizePaging(ref page, ref size);
        var q = db.WorkOrders.AsNoTracking().Where(w => w.WoType == WorkOrderType.Insurance);
        if (TryEnum<WorkOrderStatus>(status, out var st)) q = q.Where(w => w.Status == st);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            q = q.Where(w => w.WoNo.Contains(k)
                || (w.ClaimNo != null && w.ClaimNo.Contains(k))
                || db.Customers.Any(c => c.Id == w.CustomerId && c.Name.Contains(k))
                || db.Customers.Any(c => c.Id == w.InsurerId && c.Name.Contains(k))
                || db.Vehicles.Any(v => v.Id == w.VehicleId && v.PlateNo.Contains(k)));
        }
        var total = await q.CountAsync(ct);
        var raw = await q.OrderByDescending(w => w.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(w => new
            {
                w.Id, w.WoNo, w.Status, w.InsurerId, w.ClaimNo, w.LossAssessAmount,
                w.LossOverBearer, w.CreatedAt, w.DiscountAmount,
                CustomerName = db.Customers.Where(c => c.Id == w.CustomerId).Select(c => c.Name).FirstOrDefault(),
                PlateNo = db.Vehicles.Where(v => v.Id == w.VehicleId).Select(v => v.PlateNo).FirstOrDefault(),
                CarLevel = db.Vehicles.Where(v => v.Id == w.VehicleId).Select(v => v.CarLevel).FirstOrDefault(),
                InsurerName = db.Customers.Where(c => c.Id == w.InsurerId).Select(c => c.Name).FirstOrDefault(),
                GrossAmount = db.WorkOrderItems
                    .Where(i => i.WoId == w.Id && i.Status != WorkOrderItemStatus.Cancelled)
                    .Sum(i => (decimal?)(i.Qty * i.UnitPrice * i.DiscountRate / 100m)) ?? 0m,
            })
            .ToListAsync(ct);
        var rows = raw.Select(w =>
        {
            var totalAmount = Math.Round(w.GrossAmount - w.DiscountAmount, 2);
            decimal? variance = w.LossAssessAmount is > 0
                ? Math.Round((totalAmount - w.LossAssessAmount.Value) / w.LossAssessAmount.Value * 100, 2)
                : null;
            return new InsuranceClaimRow
            {
                WoId = w.Id, WoNo = w.WoNo, Status = Snake(w.Status),
                CustomerName = w.CustomerName ?? "", PlateNo = w.PlateNo ?? "", CarLevel = w.CarLevel,
                InsurerId = w.InsurerId, InsurerName = w.InsurerName, ClaimNo = w.ClaimNo,
                LossAssessAmount = w.LossAssessAmount, TotalAmount = totalAmount,
                LossVarianceRate = variance, LossOverBearer = w.LossOverBearer, CreatedAt = w.CreatedAt,
            };
        }).ToList();
        return new PagedResult<InsuranceClaimRow>(total, rows);
    }

    public async Task<List<InsurerPriceRow>> ListInsurerPricesAsync(long? insurerId,
        CancellationToken ct = default) =>
        await (from p in db.InsurerPrices.AsNoTracking()
               join c in db.Customers on p.InsurerId equals c.Id
               where insurerId == null || p.InsurerId == insurerId
               orderby p.InsurerId, p.CarLevel, p.FeeType, p.EffectiveFrom descending
               select new InsurerPriceRow
               {
                   Id = p.Id, InsurerId = p.InsurerId, InsurerName = c.Name,
                   CarLevel = p.CarLevel, FeeType = Snake(p.FeeType), PriceValue = p.PriceValue,
                   EffectiveFrom = p.EffectiveFrom, EffectiveTo = p.EffectiveTo,
               }).ToListAsync(ct);
}
