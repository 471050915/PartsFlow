using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Commissions;
using PartsFlow.Domain.Common;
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

namespace PartsFlow.Infrastructure.Persistence;

public class PartsFlowDbContext(DbContextOptions<PartsFlowDbContext> options, IStoreContext store)
    : DbContext(options), IUnitOfWork
{
    private readonly IStoreContext _store = store;

    // 计入门店账的业务单据；主数据（客户/车辆/配件/供应商/服务项目）按 C-05 全网共享，不加门店过滤器
    private static readonly HashSet<Type> StoreScopedTypes =
    [
        typeof(WorkOrder), typeof(WorkOrderItem), typeof(WorkOrderStatusLog),
        typeof(Quotation), typeof(QuotationItem),
        typeof(Settlement), typeof(SettlementPayment),
        typeof(SalesOrder), typeof(SalesOrderItem),
        typeof(MemberCard), typeof(CardTxn),
        typeof(PurchaseOrder), typeof(Stock), typeof(StockTxn), typeof(PartSerial),
        typeof(ApprovalLog), typeof(Warehouse),
        // v1.1 阶段4：业务硬规则相关单据，按门店隔离
        typeof(WorkOrderInspection), typeof(WorkOrderQuality),
        typeof(QuotationVersion), typeof(StockLock),
        typeof(SettlementTaxLine), typeof(DailyClose), typeof(SettlementRedflush),
        typeof(PurchaseRequisition), typeof(PurchaseRequisitionItem),
        typeof(PurchaseReceipt), typeof(PurchaseReceiptItem),
        typeof(PurchaseInbound), typeof(PurchaseInboundItem),
        typeof(PurchaseInvoice), typeof(PurchasePayable), typeof(PurchasePayment),
        typeof(PurchaseReturn), typeof(PurchaseReturnItem),
        typeof(SalesReturn), typeof(SalesReturnItem),
        typeof(StockBatch), typeof(StockTransfer), typeof(StockTransferItem), typeof(InternalSettlement),
        typeof(Stocktake), typeof(StocktakeItem),
        typeof(ApprovalCc), typeof(AuditLog),
        // v1.2 阶段5：提成规则与提成记录按门店隔离
        typeof(CommissionRule), typeof(CommissionRecord),
    ];

    // 关键单据自动留痕（新增/变更前后值）；细节动作另由服务显式写审计
    private static readonly HashSet<Type> AuditedTypes =
    [
        typeof(WorkOrder), typeof(WorkOrderInspection), typeof(WorkOrderQuality),
        typeof(Quotation), typeof(QuotationVersion), typeof(Settlement), typeof(DailyClose),
        typeof(SettlementRedflush), typeof(PurchaseOrder), typeof(PurchaseRequisition),
        typeof(PurchaseReceipt), typeof(PurchaseInbound), typeof(PurchaseInvoice),
        typeof(PurchasePayable), typeof(PurchasePayment), typeof(PurchaseReturn),
        typeof(SalesReturn), typeof(StockTransfer), typeof(InternalSettlement),
        typeof(Stocktake), typeof(StockLock), typeof(ApprovalLog),
        typeof(Stock), typeof(PartSerial),
        typeof(CommissionRule), typeof(CommissionRecord),
    ];

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderItem> WorkOrderItems => Set<WorkOrderItem>();
    public DbSet<WorkOrderStatusLog> WorkOrderStatusLogs => Set<WorkOrderStatusLog>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationItem> QuotationItems => Set<QuotationItem>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<SettlementPayment> SettlementPayments => Set<SettlementPayment>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderItem> SalesOrderItems => Set<SalesOrderItem>();
    public DbSet<CardTemplate> CardTemplates => Set<CardTemplate>();
    public DbSet<CardTemplateItem> CardTemplateItems => Set<CardTemplateItem>();
    public DbSet<MemberCard> MemberCards => Set<MemberCard>();
    public DbSet<CardTxn> CardTxns => Set<CardTxn>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<PartCategory> PartCategories => Set<PartCategory>();
    public DbSet<PartFamily> PartFamilies => Set<PartFamily>();
    public DbSet<PartCode> PartCodes => Set<PartCode>();
    public DbSet<PartFitment> PartFitments => Set<PartFitment>();
    public DbSet<PartImage> PartImages => Set<PartImage>();
    public DbSet<PartSupplier> PartSuppliers => Set<PartSupplier>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<ServiceItem> ServiceItems => Set<ServiceItem>();
    public DbSet<PartPricePolicy> PartPricePolicies => Set<PartPricePolicy>();
    public DbSet<ServiceItemStorePrice> ServiceItemStorePrices => Set<ServiceItemStorePrice>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<Stock> Stocks => Set<Stock>();
    public DbSet<StockTxn> StockTxns => Set<StockTxn>();
    public DbSet<PartSerial> PartSerials => Set<PartSerial>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<UserStore> UserStores => Set<UserStore>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<ApprovalLog> Approvals => Set<ApprovalLog>();
    public DbSet<InsurerPriceItem> InsurerPrices => Set<InsurerPriceItem>();
    public DbSet<WorkOrderInspection> WorkOrderInspections => Set<WorkOrderInspection>();
    public DbSet<WorkOrderQuality> WorkOrderQualities => Set<WorkOrderQuality>();
    public DbSet<QuotationVersion> QuotationVersions => Set<QuotationVersion>();
    public DbSet<StockLock> StockLocks => Set<StockLock>();
    public DbSet<SettlementTaxLine> SettlementTaxLines => Set<SettlementTaxLine>();
    public DbSet<DailyClose> DailyCloses => Set<DailyClose>();
    public DbSet<SettlementRedflush> SettlementRedflushes => Set<SettlementRedflush>();
    public DbSet<PurchaseRequisition> PurchaseRequisitions => Set<PurchaseRequisition>();
    public DbSet<PurchaseRequisitionItem> PurchaseRequisitionItems => Set<PurchaseRequisitionItem>();
    public DbSet<PurchaseReceipt> PurchaseReceipts => Set<PurchaseReceipt>();
    public DbSet<PurchaseReceiptItem> PurchaseReceiptItems => Set<PurchaseReceiptItem>();
    public DbSet<PurchaseInbound> PurchaseInbounds => Set<PurchaseInbound>();
    public DbSet<PurchaseInboundItem> PurchaseInboundItems => Set<PurchaseInboundItem>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchasePayable> PurchasePayables => Set<PurchasePayable>();
    public DbSet<PurchasePayment> PurchasePayments => Set<PurchasePayment>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnItem> PurchaseReturnItems => Set<PurchaseReturnItem>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnItem> SalesReturnItems => Set<SalesReturnItem>();
    public DbSet<StockBatch> StockBatches => Set<StockBatch>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferItem> StockTransferItems => Set<StockTransferItem>();
    public DbSet<InternalSettlement> InternalSettlements => Set<InternalSettlement>();
    public DbSet<Stocktake> Stocktakes => Set<Stocktake>();
    public DbSet<StocktakeItem> StocktakeItems => Set<StocktakeItem>();
    public DbSet<ApprovalCc> ApprovalCcs => Set<ApprovalCc>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<CommissionRule> CommissionRules => Set<CommissionRule>();
    public DbSet<CommissionRecord> CommissionRecords => Set<CommissionRecord>();
    public DbSet<SysConfig> SysConfigs => Set<SysConfig>();

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampAuditFields();
        var pending = CollectAudits();
        var result = await base.SaveChangesAsync(cancellationToken);
        if (pending.Count > 0)
        {
            await WriteAuditsAsync(pending, cancellationToken);
            result += await base.SaveChangesAsync(cancellationToken);
        }
        return result;
    }

    public override int SaveChanges()
    {
        StampAuditFields();
        var pending = CollectAudits();
        var result = base.SaveChanges();
        if (pending.Count > 0)
        {
            WriteAuditsAsync(pending, CancellationToken.None).GetAwaiter().GetResult();
            result += base.SaveChanges();
        }
        return result;
    }

    private sealed record AuditEntry(EntityEntry Entry, Type Type, EntityState State, string? BeforeJson,
        string? AfterJson, string ChangedProps);

    private static readonly HashSet<string> AuditSkipProps =
        ["StoreId", "CreatedBy", "UpdatedBy", "CreatedAt", "UpdatedAt", "DeletedAt"];

    private List<AuditEntry> CollectAudits()
    {
        var list = new List<AuditEntry>();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is not BaseEntity) continue;
            var type = entry.Entity.GetType();
            if (!AuditedTypes.Contains(type)) continue;
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            var before = entry.State is EntityState.Modified or EntityState.Deleted
                ? Snapshot(entry, entry.OriginalValues)
                : null;
            var after = entry.State is EntityState.Added or EntityState.Modified
                ? Snapshot(entry, entry.CurrentValues)
                : null;
            var changed = entry.State switch
            {
                EntityState.Added => "all",
                EntityState.Deleted => "all",
                _ => string.Join(",", entry.Properties
                    .Where(p => p.IsModified && !AuditSkipProps.Contains(p.Metadata.Name))
                    .Select(p => p.Metadata.Name)),
            };
            if (entry.State == EntityState.Modified && changed.Length == 0) continue;
            list.Add(new AuditEntry(entry, type, entry.State, before, after, changed));
        }
        return list;
    }

    private static string Snapshot(EntityEntry entry, PropertyValues values)
    {
        var dict = new Dictionary<string, object?>();
        foreach (var prop in entry.Properties)
        {
            if (AuditSkipProps.Contains(prop.Metadata.Name)) continue;
            if (prop.Metadata.IsPrimaryKey() && values == entry.OriginalValues) continue;
            var value = values[prop.Metadata.Name];
            if (value is Enum e) value = PartsFlow.Domain.WorkOrders.WorkOrder.Db(e);
            dict[prop.Metadata.Name] = value is DateTime dt ? dt.ToString("yyyy-MM-dd HH:mm:ss") : value;
        }
        return JsonSerializer.Serialize(dict);
    }

    private async Task WriteAuditsAsync(List<AuditEntry> pending, CancellationToken ct)
    {
        var now = DateTime.Now;
        var uid = _store.UserId;
        foreach (var p in pending)
        {
            var id = p.Entry.Property("Id").CurrentValue is long lid ? lid : 0L;
            var action = p.State switch
            {
                EntityState.Added => "added",
                EntityState.Deleted => "deleted",
                _ => "modified",
            };
            var log = new AuditLog
            {
                BizType = p.Type.Name,
                BizId = id,
                BizNo = id.ToString(),
                Action = action,
                Summary = $"{p.Type.Name}#{id} {action} [{Truncate(p.ChangedProps, 200)}]",
                BeforeJson = p.BeforeJson,
                AfterJson = p.AfterJson,
                OperatorId = uid,
                StoreId = _store.StoreId,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = uid,
                UpdatedBy = uid,
            };
            AuditLogs.Add(log);
        }
        await Task.CompletedTask;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];

    private void StampAuditFields()
    {
        var now = DateTime.Now;
        var uid = _store.UserId;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            var storeScoped = StoreScopedTypes.Contains(entry.Metadata.ClrType);
            if (entry.State == EntityState.Added)
            {
                if (storeScoped && entry.Entity.StoreId == 0) entry.Entity.StoreId = _store.StoreId;
                if (entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
                if (entry.Entity.UpdatedAt == default) entry.Entity.UpdatedAt = now;
                if (entry.Entity.CreatedBy is null && uid.HasValue) entry.Entity.CreatedBy = uid;
                if (uid.HasValue) entry.Entity.UpdatedBy = uid;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                if (uid.HasValue) entry.Entity.UpdatedBy = uid;
            }
        }
        foreach (var entry in ChangeTracker.Entries<WorkOrderStatusLog>())
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.StoreId == 0) entry.Entity.StoreId = _store.StoreId;
                if (entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
            }
        foreach (var entry in ChangeTracker.Entries<SettlementPayment>())
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.StoreId == 0) entry.Entity.StoreId = _store.StoreId;
                if (entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
            }
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // 枚举统一存 snake_case 字符串（与 DDL 一致）
        var openConverter = typeof(SnakeCaseEnumConverter<>);
        foreach (var entityType in mb.Model.GetEntityTypes())
            foreach (var property in entityType.GetProperties())
                if (property.ClrType.IsEnum)
                    property.SetValueConverter((ValueConverter)Activator.CreateInstance(
                        openConverter.MakeGenericType(property.ClrType))!);

        mb.Entity<WorkOrder>(b =>
        {
            b.ToTable("work_order");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.WoId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.StatusLogs).WithOne().HasForeignKey(x => x.WoId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<WorkOrderItem>(b =>
        {
            b.ToTable("work_order_item");
            b.Ignore(x => x.TempKey);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<WorkOrderStatusLog>(b => b.ToTable("work_order_status_log"));

        mb.Entity<Quotation>(b =>
        {
            b.ToTable("quotation");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.QuotationId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<QuotationItem>(b =>
        {
            b.ToTable("quotation_item");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Settlement>(b =>
        {
            b.ToTable("settlement");
            b.HasMany(x => x.Payments).WithOne().HasForeignKey(x => x.SettlementId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.BizType, x.BizId });
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<SettlementPayment>(b => b.ToTable("settlement_payment"));

        mb.Entity<SalesOrder>(b =>
        {
            b.ToTable("sales_order");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.SoId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<SalesOrderItem>(b =>
        {
            b.ToTable("sales_order_item");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<CardTemplate>(b =>
        {
            b.ToTable("card_template");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<CardTemplateItem>(b =>
        {
            b.ToTable("card_template_item");
            // 表中无 created_by/updated_by 列
            b.Ignore(x => x.CreatedBy);
            b.Ignore(x => x.UpdatedBy);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<MemberCard>(b =>
        {
            b.ToTable("member_card");
            b.HasMany(x => x.Txns).WithOne().HasForeignKey(x => x.CardId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Template).WithMany().HasForeignKey(x => x.TemplateId);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        // card_txn 为 append-only 表：无 updated/deleted 列
        mb.Entity<CardTxn>(b =>
        {
            b.ToTable("card_txn");
            b.Ignore(x => x.CreatedBy);
            b.Ignore(x => x.UpdatedBy);
            b.Ignore(x => x.UpdatedAt);
            b.Ignore(x => x.DeletedAt);
        });

        mb.Entity<Customer>(b =>
        {
            b.ToTable("customer");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Vehicle>(b =>
        {
            b.ToTable("vehicle");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Part>(b =>
        {
            b.ToTable("part");
            b.HasQueryFilter(x => x.DeletedAt == null);
            b.HasOne(x => x.Family).WithMany().HasForeignKey(x => x.FamilyId);
            b.HasMany(x => x.Codes).WithOne().HasForeignKey(x => x.PartId);
            b.HasMany(x => x.Fitments).WithOne().HasForeignKey(x => x.PartId);
            b.HasMany(x => x.PartSuppliers).WithOne().HasForeignKey(x => x.PartId);
            b.HasMany(x => x.Images).WithOne().HasForeignKey(x => x.PartId);
        });

        mb.Entity<PartCategory>(b =>
        {
            b.ToTable("part_category");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PartFamily>(b =>
        {
            b.ToTable("part_family");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PartCode>(b =>
        {
            b.ToTable("part_code");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PartFitment>(b =>
        {
            b.ToTable("part_fitment");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PartImage>(b =>
        {
            b.ToTable("part_image");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PartSupplier>(b =>
        {
            b.ToTable("part_supplier");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Supplier>(b =>
        {
            b.ToTable("supplier");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Warehouse>(b =>
        {
            b.ToTable("warehouse");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<ServiceItem>(b =>
        {
            b.ToTable("service_item");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PartPricePolicy>(b =>
        {
            b.ToTable("part_price_policy");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<ServiceItemStorePrice>(b =>
        {
            b.ToTable("service_item_store_price");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PurchaseOrder>(b =>
        {
            b.ToTable("purchase_order");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.PoId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<PurchaseOrderItem>(b =>
        {
            b.ToTable("purchase_order_item");
            b.Ignore(x => x.TempKey);
        });

        mb.Entity<Stock>(b =>
        {
            b.ToTable("stock");
            b.HasIndex(x => new { x.WarehouseId, x.PartId }).IsUnique();
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        // stock_txn 为 append-only 表：无 updated/deleted 列
        mb.Entity<StockTxn>(b =>
        {
            b.ToTable("stock_txn");
            b.Ignore(x => x.CreatedBy);
            b.Ignore(x => x.UpdatedBy);
            b.Ignore(x => x.UpdatedAt);
            b.Ignore(x => x.DeletedAt);
        });

        // part_serial 无 created_by/updated_by/deleted_at 列
        mb.Entity<PartSerial>(b =>
        {
            b.ToTable("part_serial");
            b.Ignore(x => x.CreatedBy);
            b.Ignore(x => x.UpdatedBy);
            b.Ignore(x => x.DeletedAt);
        });

        mb.Entity<AppUser>(b =>
        {
            b.ToTable("app_user");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Role>(b =>
        {
            b.ToTable("role");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Permission>(b =>
        {
            b.ToTable("permission");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<UserRole>(b =>
        {
            b.ToTable("user_role");
            b.HasKey(x => new { x.UserId, x.RoleId });
        });

        mb.Entity<RolePermission>(b =>
        {
            b.ToTable("role_permission");
            b.HasKey(x => new { x.RoleId, x.PermId });
        });

        mb.Entity<ApprovalLog>(b =>
        {
            b.ToTable("approval_log");
            b.Ignore(x => x.Chain); // 计算属性（ChainJson 反序列化视图），非导航
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        // ---- v1.1 阶段4 新表映射 ----
        mb.Entity<WorkOrderInspection>(b =>
        {
            b.ToTable("work_order_inspection");
            b.Ignore(x => x.PoaSigned);
            b.HasIndex(x => x.WoId).IsUnique();
        });
        mb.Entity<WorkOrderQuality>(b =>
        {
            b.ToTable("work_order_quality");
            // 追加式表：无 updated/deleted/created_by/updated_by 列
            b.Ignore(x => x.CreatedBy);
            b.Ignore(x => x.UpdatedBy);
            b.Ignore(x => x.UpdatedAt);
            b.Ignore(x => x.DeletedAt);
        });
        mb.Entity<QuotationVersion>(b =>
        {
            b.ToTable("quotation_version");
            b.HasIndex(x => new { x.QuotationId, x.VersionNo }).IsUnique();
        });
        mb.Entity<StockLock>(b =>
        {
            b.ToTable("stock_lock");
        });
        mb.Entity<SettlementTaxLine>(b => b.ToTable("settlement_tax_line"));
        mb.Entity<DailyClose>(b =>
        {
            b.ToTable("daily_close");
            b.HasIndex(x => x.CloseNo).IsUnique();
        });
        mb.Entity<SettlementRedflush>(b =>
        {
            b.ToTable("settlement_redflush");
            b.HasIndex(x => x.RedNo).IsUnique();
        });
        mb.Entity<PurchaseRequisition>(b =>
        {
            b.ToTable("purchase_requisition");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ReqId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<PurchaseRequisitionItem>(b => b.ToTable("purchase_requisition_item"));
        mb.Entity<PurchaseReceipt>(b =>
        {
            b.ToTable("purchase_receipt");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ReceiptId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<PurchaseReceiptItem>(b => b.ToTable("purchase_receipt_item"));
        mb.Entity<PurchaseInbound>(b =>
        {
            b.ToTable("purchase_inbound");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.InboundId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<PurchaseInboundItem>(b => b.ToTable("purchase_inbound_item"));
        mb.Entity<PurchaseInvoice>(b => b.ToTable("purchase_invoice"));
        mb.Entity<PurchasePayable>(b => b.ToTable("purchase_payable"));
        mb.Entity<PurchasePayment>(b => b.ToTable("purchase_payment"));
        mb.Entity<PurchaseReturn>(b =>
        {
            b.ToTable("purchase_return");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ReturnId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<PurchaseReturnItem>(b => b.ToTable("purchase_return_item"));
        mb.Entity<SalesReturn>(b =>
        {
            b.ToTable("sales_return");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.ReturnId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<SalesReturnItem>(b =>
        {
            b.ToTable("sales_return_item");
            b.Ignore(x => x.CreatedBy);
            b.Ignore(x => x.UpdatedBy);
        });
        mb.Entity<StockBatch>(b =>
        {
            b.ToTable("stock_batch");
            b.HasIndex(x => new { x.WarehouseId, x.PartId, x.BatchNo }).IsUnique();
        });
        mb.Entity<StockTransfer>(b =>
        {
            b.ToTable("stock_transfer");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<StockTransferItem>(b => b.ToTable("stock_transfer_item"));
        mb.Entity<InternalSettlement>(b =>
        {
            b.ToTable("internal_settlement");
            b.HasIndex(x => x.SettleNo).IsUnique();
            b.HasIndex(x => x.TransferId).IsUnique();
        });
        mb.Entity<Stocktake>(b =>
        {
            b.ToTable("stocktake");
            b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.StocktakeId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.StocktakeNo).IsUnique();
        });
        mb.Entity<StocktakeItem>(b => b.ToTable("stocktake_item"));
        mb.Entity<ApprovalCc>(b =>
        {
            b.ToTable("approval_cc");
            b.HasIndex(x => new { x.ApprovalId, x.UserId }).IsUnique();
        });

        // ---- v1.2 阶段5 新表映射 ----
        mb.Entity<CommissionRule>(b =>
        {
            // 既有 commission_rule 为早期技师等级覆写表，新提成规则表另起 commission_policy
            b.ToTable("commission_policy");
        });
        mb.Entity<CommissionRecord>(b =>
        {
            b.ToTable("commission_record");
            b.HasIndex(x => new { x.StoreId, x.SettlementId, x.SourceType, x.SourceItemId, x.UserId, x.CommissionType })
                .IsUnique()
                .HasDatabaseName("uk_commission_record");
        });
        mb.Entity<AuditLog>(b =>
        {
            b.ToTable("audit_log");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });
        mb.Entity<SysConfig>(b =>
        {
            b.ToTable("sys_config");
            b.HasIndex(x => x.ConfigKey).IsUnique();
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<InsurerPriceItem>(b =>
        {
            b.ToTable("insurer_price_item");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<Store>(b =>
        {
            b.ToTable("store");
            b.HasQueryFilter(x => x.DeletedAt == null);
        });

        mb.Entity<UserStore>(b =>
        {
            b.ToTable("user_store");
            b.HasKey(x => new { x.UserId, x.StoreId });
        });

        // ---- 多门店隔离：业务单据按当前门店过滤（C-01），主数据保持全网共享（C-05）----
        mb.Entity<WorkOrder>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<WorkOrderItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<WorkOrderStatusLog>().HasQueryFilter(x => x.StoreId == _store.StoreId);
        mb.Entity<Quotation>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<QuotationItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<Settlement>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SettlementPayment>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SalesOrder>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SalesOrderItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<MemberCard>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<CardTxn>().HasQueryFilter(x => x.StoreId == _store.StoreId);
        mb.Entity<PurchaseOrder>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<Stock>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<StockTxn>().HasQueryFilter(x => x.StoreId == _store.StoreId);
        mb.Entity<PartSerial>().HasQueryFilter(x => x.StoreId == _store.StoreId);
        mb.Entity<ApprovalLog>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<Warehouse>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);

        // v1.1 阶段4 新表门店过滤
        mb.Entity<WorkOrderInspection>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<WorkOrderQuality>().HasQueryFilter(x => x.StoreId == _store.StoreId);
        mb.Entity<QuotationVersion>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<StockLock>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SettlementTaxLine>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<DailyClose>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SettlementRedflush>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseRequisition>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseRequisitionItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseReceipt>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseReceiptItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseInbound>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseInboundItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseInvoice>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchasePayable>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchasePayment>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseReturn>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<PurchaseReturnItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SalesReturn>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<SalesReturnItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<StockBatch>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<StockTransfer>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<StockTransferItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<InternalSettlement>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<Stocktake>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<StocktakeItem>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<ApprovalCc>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);

        // v1.2 阶段5 新表门店过滤
        mb.Entity<CommissionRule>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
        mb.Entity<CommissionRecord>().HasQueryFilter(x => x.DeletedAt == null && x.StoreId == _store.StoreId);
    }
}
