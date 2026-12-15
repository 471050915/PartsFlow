using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record CreateIntakeInput(long CustomerId, long VehicleId, int IntakeMileage,
    string? FaultDesc = null, string WoType = "repair", string Source = "walkin", long OperatorId = 1);

public record AddItemInput(string ItemType, long? RefId, string ItemName, decimal Qty, decimal UnitPrice,
    long OperatorId, string? QualityGrade = null, decimal DiscountRate = 100m, long? TechId = null);

public record WorkOrderDto(long Id, string WoNo, string WoType, string Status,
    decimal PartsAmount, decimal LaborAmount, decimal AuxAmount, decimal ManageAmount, decimal OtherAmount,
    decimal GrossAmount, decimal DiscountAmount, decimal TotalAmount, decimal ManageFeeRate, string? SuspendReason);

public record WorkOrderDetailDto(long Id, string WoNo, string WoType, string Status,
    long CustomerId, string CustomerName, string CustomerPhone, long VehicleId,
    string PlateNo, string? Brand, string? Series, string? Vin,
    int? IntakeMileage, string? FaultDesc, string Source, long? SettlementId, DateTime CreatedAt, string? SuspendReason,
    decimal PartsAmount, decimal LaborAmount, decimal AuxAmount, decimal ManageAmount, decimal OtherAmount,
    decimal GrossAmount, decimal DiscountAmount, decimal TotalAmount, decimal ManageFeeRate,
    List<WorkOrderItemDto> Items, List<WorkOrderLogDto> Logs,
    long? InsurerId = null, string? InsurerName = null, string? ClaimNo = null,
    decimal? LossAssessAmount = null, string? LossOverBearer = null, decimal? LossVarianceRate = null,
    decimal? SalvageAmount = null, string? SalvageNote = null, long? MainTechId = null,
    bool InspectionCompleted = false, bool PoaSigned = false, bool ReworkFlag = false,
    long? ParentWoId = null, long? QuotationId = null, string? VoidReason = null,
    InspectionDto? Inspection = null, List<QcRecordDto>? QcRecords = null);

public record WorkOrderItemDto(long Id, string ItemType, long? RefId, string ItemName, string? QualityGrade,
    decimal Qty, decimal UnitPrice, decimal? StdHours, decimal? ActualHours, long? TechId, decimal DiscountRate,
    decimal LineAmount, string ItemSource, string ConfirmStatus, string Status);

public record WorkOrderLogDto(string? FromStatus, string ToStatus, string Action, long OperatorId,
    string? Remark, DateTime CreatedAt);

public class WorkOrderAppService(IWorkOrderRepository repo, ICustomerRepository customerRepo,
    IVehicleRepository vehicleRepo, IUnitOfWork uow, HardRulesAppService hard)
{
    public async Task<WorkOrderDto> CreateIntakeAsync(CreateIntakeInput input, CancellationToken ct = default)
    {
        if (!Enum.TryParse<WorkOrderType>(input.WoType, true, out var type))
            throw new DomainException($"未知工单类型：{input.WoType}");
        var woNo = await repo.NextWoNoAsync(ct);
        var wo = WorkOrder.CreateIntake(woNo, type, input.CustomerId, input.VehicleId,
            input.OperatorId, input.IntakeMileage, input.FaultDesc, input.Source);
        await repo.AddAsync(wo, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(wo);
    }

    public async Task<WorkOrderDetailDto?> GetDetailAsync(long id, CancellationToken ct = default)
    {
        var wo = await repo.GetWithItemsAsync(id, ct);
        if (wo is null) return null;
        var customer = await customerRepo.GetByIdAsync(wo.CustomerId, ct);
        var vehicle = await vehicleRepo.GetByIdAsync(wo.VehicleId, ct);
        var insurer = wo.InsurerId is long insurerId ? await customerRepo.GetByIdAsync(insurerId, ct) : null;
        var (salvageAmount, salvageNote) = ParseSalvage(wo.Salvage);
        return new WorkOrderDetailDto(wo.Id, wo.WoNo, WorkOrder.Db(wo.WoType), WorkOrder.Db(wo.Status),
            wo.CustomerId, customer?.Name ?? $"客户{wo.CustomerId}", customer?.Phone ?? "",
            wo.VehicleId, vehicle?.PlateNo ?? $"车辆{wo.VehicleId}", vehicle?.Brand, vehicle?.Series, vehicle?.Vin,
            wo.IntakeMileage, wo.FaultDesc, wo.Source, wo.SettlementId, wo.CreatedAt, wo.SuspendReason,
            wo.PartsAmount, wo.LaborAmount, wo.AuxAmount, wo.ManageAmount, wo.OtherAmount,
            wo.GrossAmount, wo.DiscountAmount, wo.TotalAmount, wo.ManageFeeRate,
            wo.Items.OrderBy(i => i.Id).Select(i => new WorkOrderItemDto(i.Id, WorkOrder.Db(i.ItemType),
                i.RefId, i.ItemName, i.QualityGrade, i.Qty, i.UnitPrice, i.StdHours, i.ActualHours, i.TechId,
                i.DiscountRate, i.LineAmount, WorkOrder.Db(i.ItemSource), WorkOrder.Db(i.ConfirmStatus),
                WorkOrder.Db(i.Status))).ToList(),
            wo.StatusLogs.OrderBy(l => l.Id).Select(l => new WorkOrderLogDto(l.FromStatus, l.ToStatus,
                l.Action, l.OperatorId, l.Remark, l.CreatedAt)).ToList(),
            wo.InsurerId, insurer?.Name, wo.ClaimNo, wo.LossAssessAmount, wo.LossOverBearer,
            wo.LossVarianceRate, salvageAmount, salvageNote, wo.MainTechId,
            wo.InspectionCompleted, wo.PoaSigned, wo.ReworkFlag, wo.ParentWoId, wo.QuotationId,
            wo.VoidReason, await hard.GetInspectionAsync(wo.Id, ct), await hard.ListQcAsync(wo.Id, ct));
    }

    private static (decimal? Amount, string? Note) ParseSalvage(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (null, null);
        try
        {
            using var doc = JsonDocument.Parse(json);
            decimal? amount = null;
            string? note = null;
            if (doc.RootElement.TryGetProperty("amount", out var a) && a.TryGetDecimal(out var av))
                amount = av;
            if (doc.RootElement.TryGetProperty("note", out var n) && n.ValueKind == JsonValueKind.String)
                note = n.GetString();
            return (amount, note);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    public async Task<WorkOrderDto?> GetAsync(long id, CancellationToken ct = default)
    {
        var wo = await repo.GetWithItemsAsync(id, ct);
        return wo is null ? null : ToDto(wo);
    }

    public async Task<WorkOrderDto> TransitionAsync(long id, string to, string action, long operatorId,
        string? remark = null, CancellationToken ct = default)
    {
        var wo = await LoadAsync(id, ct);
        if (!Enum.TryParse<WorkOrderStatus>(Normalize(to), out var target))
            throw new DomainException($"未知目标状态：{to}");
        if (target == WorkOrderStatus.Quoted) await hard.RequireQuoteGateAsync(wo, ct);
        if (target == WorkOrderStatus.Settling) await hard.EnsureQcPassedAsync(wo.Id, ct);
        wo.TransitionTo(target, action, operatorId, remark);
        await uow.SaveChangesAsync(ct);
        return ToDto(wo);
    }

    public async Task<WorkOrderDto> AddItemAsync(long id, AddItemInput input, CancellationToken ct = default)
    {
        var wo = await LoadAsync(id, ct);
        if (!Enum.TryParse<WorkOrderItemType>(Normalize(input.ItemType), out var itemType))
            throw new DomainException($"未知明细类型：{input.ItemType}");
        wo.AddItem(itemType, input.RefId, input.ItemName, input.Qty, input.UnitPrice,
            input.QualityGrade, input.DiscountRate, input.TechId);
        await uow.SaveChangesAsync(ct);
        return ToDto(wo);
    }

    public async Task<WorkOrderDto> AddOnItemAsync(long id, AddItemInput input, CancellationToken ct = default)
    {
        var wo = await LoadAsync(id, ct);
        if (!Enum.TryParse<WorkOrderItemType>(Normalize(input.ItemType), out var itemType))
            throw new DomainException($"未知明细类型：{input.ItemType}");
        wo.AddOnItem(itemType, input.RefId, input.ItemName, input.Qty, input.UnitPrice, input.OperatorId, input.QualityGrade);
        await uow.SaveChangesAsync(ct);
        return ToDto(wo);
    }

    public async Task<WorkOrderDto> ConfirmAddOnAsync(long id, long itemId, string evidence, long operatorId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(evidence))
            throw new DomainException("增项确认必须留存证据（签字/微信确认/照片）");
        var wo = await LoadAsync(id, ct);
        wo.ConfirmAddOn(itemId, EvidenceJson.Normalize(evidence), operatorId);
        await uow.SaveChangesAsync(ct);
        return ToDto(wo);
    }

    private async Task<WorkOrder> LoadAsync(long id, CancellationToken ct) =>
        await repo.GetWithItemsAsync(id, ct) ?? throw new DomainException($"工单 {id} 不存在");

    private static string Normalize(string dbValue) =>
        string.Concat(dbValue.Split('_').Select(s => char.ToUpper(s[0]) + s[1..]));

    private static WorkOrderDto ToDto(WorkOrder wo) => new(
        wo.Id, wo.WoNo, WorkOrder.Db(wo.WoType), WorkOrder.Db(wo.Status),
        wo.PartsAmount, wo.LaborAmount, wo.AuxAmount, wo.ManageAmount, wo.OtherAmount,
        wo.GrossAmount, wo.DiscountAmount, wo.TotalAmount, wo.ManageFeeRate, wo.SuspendReason);
}
