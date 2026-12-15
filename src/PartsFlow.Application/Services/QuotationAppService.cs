using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Insurance;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record QuotationItemInput(string ItemType, long? RefId, string ItemName, decimal Qty, decimal UnitPrice,
    string? QualityGrade = null, decimal? StdHours = null, decimal DiscountRate = 100m, bool LossAssessFlag = false);

public record CreateQuotationInput(long CustomerId, long VehicleId, long? InsurerId = null,
    DateOnly? ValidUntil = null, List<QuotationItemInput> Items = null!, long? WoId = null);

public record QuotationDto(long Id, string QuoteNo, string Status, long CustomerId, long VehicleId,
    long? InsurerId, long? WoId, DateOnly? ValidUntil,
    decimal PartsAmount, decimal LaborAmount, decimal AuxAmount, decimal ManageAmount, decimal OtherAmount,
    decimal TotalAmount, decimal ManageFeeRate, List<QuotationItemDto> Items,
    int Version = 1, int? ConfirmedVersion = null, long? ConfirmedBy = null, DateTime? ConfirmedAt = null,
    long? SourceWoId = null);

public record QuotationItemDto(string ItemType, string ItemName, string? QualityGrade, decimal Qty,
    decimal UnitPrice, decimal DiscountRate, decimal LineAmount, bool LossAssessFlag, long? RefId = null);

public class QuotationAppService(IQuotationRepository quoteRepo, IWorkOrderRepository woRepo,
    IPartRepository partRepo, IApprovalRepository approvalRepo, IVehicleRepository vehicleRepo,
    IInsurerPriceRepository priceRepo, IMasterDataRepository masterRepo, IUnitOfWork uow,
    HardRulesAppService hard)
{
    public async Task<QuotationDto> CreateAsync(CreateQuotationInput input, CancellationToken ct = default)
    {
        if (input.WoId is not long sourceWoId)
            throw new DomainException("报价单必须关联接车工单（woId），且工单需完成环检并签署委托书");
        var wo = await woRepo.GetWithItemsAsync(sourceWoId, ct)
            ?? throw new DomainException($"工单 {sourceWoId} 不存在");
        await hard.RequireQuoteGateAsync(wo, ct);

        var quoteNo = await quoteRepo.NextQuoteNoAsync(ct);
        var q = Quotation.Create(quoteNo, input.CustomerId, input.VehicleId, input.InsurerId, input.ValidUntil);
        q.SetSourceWorkOrder(sourceWoId);
        var manageCap = await ApplyItemsAsync(q, input.Items, ct);
        q.CheckManageFeeCap(manageCap);
        await quoteRepo.AddAsync(q, ct);
        await uow.SaveChangesAsync(ct);
        await hard.RecordQuotationVersionAsync(q, "draft", ct);
        return ToDto(q);
    }

    public async Task<QuotationDto> UpdateAsync(long id, List<QuotationItemInput> items,
        CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        if (q.Status != QuotationStatus.Draft)
            throw new DomainException("只有草稿状态的报价单可以修改（旧版本只读保留）");
        if (items is null or { Count: 0 }) throw new DomainException("报价明细不能为空");
        q.IncrementVersion();
        q.ClearItems();
        var manageCap = await ApplyItemsAsync(q, items, ct);
        q.CheckManageFeeCap(manageCap);
        await hard.RecordQuotationVersionAsync(q, "draft", ct);
        return ToDto(q);
    }

    public async Task<List<QuotationVersionDto>> GetVersionsAsync(long id, CancellationToken ct = default)
    {
        _ = await LoadAsync(id, ct);
        return await hard.GetQuotationVersionsAsync(id, ct);
    }

    public async Task<LockCheckDto> LockCheckAsync(long id, CancellationToken ct = default) =>
        await hard.GetLockCheckAsync(id, ct);

    public async Task<QuotationDto> ReleaseLocksAsync(long id, CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        await hard.ReleaseQuotationLocksAsync(q.Id, "手动释放锁货", ct);
        return ToDto(q);
    }

    private async Task<decimal> ApplyItemsAsync(Quotation q, List<QuotationItemInput>? items, CancellationToken ct)
    {
        // 理赔报价自动套保司协议价：工时单价 / 原厂件与品牌件折扣 / 管理费上限
        Dictionary<InsurerFeeType, decimal> prices = new();
        var manageCap = 10m;
        if (q.InsurerId is long insurerId)
        {
            var vehicle = await vehicleRepo.GetByIdAsync(q.VehicleId, ct);
            prices = await priceRepo.GetEffectiveMapAsync(insurerId, vehicle?.CarLevel,
                DateOnly.FromDateTime(DateTime.Today), ct);
            if (prices.TryGetValue(InsurerFeeType.ManageFeeCap, out var cap)) manageCap = cap;
        }

        foreach (var i in items ?? new List<QuotationItemInput>())
        {
            if (!Enum.TryParse<WorkOrderItemType>(Normalize(i.ItemType), out var itemType))
                throw new DomainException($"未知明细类型：{i.ItemType}");
            var unitPrice = i.UnitPrice;
            var discountRate = i.DiscountRate;
            if (itemType == WorkOrderItemType.Labor
                && prices.TryGetValue(InsurerFeeType.LaborPrice, out var laborPrice))
                unitPrice = laborPrice;
            if (itemType == WorkOrderItemType.Part)
            {
                if (i.QualityGrade == "original"
                    && prices.TryGetValue(InsurerFeeType.OriginalDiscount, out var originalDiscount))
                    discountRate = originalDiscount;
                else if (i.QualityGrade == "brand"
                    && prices.TryGetValue(InsurerFeeType.BrandDiscount, out var brandDiscount))
                    discountRate = brandDiscount;
            }
            q.AddItem(itemType, i.RefId, i.ItemName, i.Qty, unitPrice, i.QualityGrade, i.StdHours,
                discountRate, i.LossAssessFlag);
        }
        return manageCap;
    }

    public async Task<QuotationDto?> GetAsync(long id, CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        return ToDto(q);
    }

    public async Task<QuotationDto> SendAsync(long id, CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        // 低于最低售价（底价）的配件报价需店长审批通过后才能发送，发送时消费审批单
        var violations = await QuoteFloorGuard.FindAsync(q, partRepo, masterRepo, ct);
        Domain.Approvals.ApprovalLog? priceApproval = null;
        if (violations.Count > 0)
        {
            priceApproval = await approvalRepo.GetConsumableAsync("quotation_price", q.Id, ct)
                ?? throw new DomainException($"存在 {violations.Count} 项低于最低售价（底价）的明细，需店长审批通过后才能发送");
        }
        q.Send();
        priceApproval?.MarkConsumed(DateTime.Now);
        await uow.SaveChangesAsync(ct);
        await hard.MarkQuotationVersionStatusAsync(q, "sent", ct);
        return ToDto(q);
    }

    public async Task<QuotationDto> ConfirmAsync(long id, string evidenceJson, long operatorId,
        CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        await hard.ConfirmQuotationAsync(q, evidenceJson, operatorId, ct);
        return ToDto(q);
    }

    public async Task<QuotationDto> RejectAsync(long id, string reason, CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        q.Reject(EvidenceJson.Normalize(reason));
        await hard.ReleaseQuotationLocksAsync(q.Id, "报价单作废/拒绝", ct);
        await uow.SaveChangesAsync(ct);
        await hard.MarkQuotationVersionStatusAsync(q, "rejected", ct);
        return ToDto(q);
    }

    public async Task<WorkOrderDto> ConvertAsync(long id, int intakeMileage, long operatorId,
        string woType = "repair", CancellationToken ct = default)
    {
        var q = await LoadAsync(id, ct);
        if (!Enum.TryParse<WorkOrderType>(Normalize(woType), out var type))
            throw new DomainException($"未知工单类型：{woType}");
        if (q.SourceWoId is long sourceWoId)
        {
            var existing = await woRepo.GetWithItemsAsync(sourceWoId, ct)
                ?? throw new DomainException($"原接车工单 {sourceWoId} 不存在");
            var converted = await hard.ConvertQuotationToExistingWorkOrderAsync(q, existing,
                "quote_converted", operatorId, ct);
            return new WorkOrderDto(converted.Id, converted.WoNo, WorkOrder.Db(converted.WoType),
                WorkOrder.Db(converted.Status), converted.PartsAmount, converted.LaborAmount,
                converted.AuxAmount, converted.ManageAmount, converted.OtherAmount, converted.GrossAmount,
                converted.DiscountAmount, converted.TotalAmount, converted.ManageFeeRate,
                converted.SuspendReason);
        }
        var woNo = await woRepo.NextWoNoAsync(ct);
        var wo = q.ToWorkOrder(woNo, type, intakeMileage, operatorId);
        await woRepo.AddAsync(wo, ct);
        await uow.SaveChangesAsync(ct); // 先落工单拿到 Id
        q.MarkConverted(wo.Id);
        await uow.SaveChangesAsync(ct);
        await hard.AttachLocksToWorkOrderAsync(q.Id, wo.Id, ct);
        await hard.MarkQuotationVersionStatusAsync(q, "converted", ct);
        return new WorkOrderDto(wo.Id, wo.WoNo, WorkOrder.Db(wo.WoType), WorkOrder.Db(wo.Status),
            wo.PartsAmount, wo.LaborAmount, wo.AuxAmount, wo.ManageAmount, wo.OtherAmount,
            wo.GrossAmount, wo.DiscountAmount, wo.TotalAmount, wo.ManageFeeRate, wo.SuspendReason);
    }

    private async Task<Quotation> LoadAsync(long id, CancellationToken ct) =>
        await quoteRepo.GetWithItemsAsync(id, ct) ?? throw new DomainException($"报价单 {id} 不存在");

    internal static string Normalize(string dbValue) =>
        string.Concat(dbValue.Split('_').Select(s => char.ToUpper(s[0]) + s[1..]));

    private static QuotationDto ToDto(Quotation q) => new(
        q.Id, q.QuoteNo, WorkOrder.Db(q.Status), q.CustomerId, q.VehicleId, q.InsurerId, q.WoId, q.ValidUntil,
        q.PartsAmount, q.LaborAmount, q.AuxAmount, q.ManageAmount, q.OtherAmount,
        q.TotalAmount, q.ManageFeeRate,
        q.Items.Select(i => new QuotationItemDto(WorkOrder.Db(i.ItemType), i.ItemName, i.QualityGrade,
            i.Qty, i.UnitPrice, i.DiscountRate, i.LineAmount, i.LossAssessFlag, i.RefId)).ToList(),
        q.Version, q.ConfirmedVersion, q.ConfirmedBy, q.ConfirmedAt, q.SourceWoId);
}
