using System.Text.Json;
using System.Text.RegularExpressions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record InspectionInput(string ExteriorJson, string InteriorJson, string FunctionJson, string SafetyJson,
    List<string>? Photos, int DamageCloseupCount, string? BelongingsJson, string FuelLevel, string CustomerStatement);

public record InspectionDto(long? Id, long WoId, string? ExteriorJson, string? InteriorJson, string? FunctionJson,
    string? SafetyJson, int PhotoCount, int DamageCloseupCount, string? BelongingsJson, string? FuelLevel,
    string? CustomerStatement, bool Completed, bool PoaSigned, string? PoaSignType, string? PoaSigner,
    string? PoaSignature, string? PoaScanUrl, DateTime? PoaSignedAt);

public record PoaInput(string SignType, string Signer, string? Signature, string? ScanUrl);

public record QcInput(string CheckType, long CheckerId, string Result, string? FailReason, string? Photos,
    bool RoadTest = false);

public record QcRecordDto(long Id, long WoId, string CheckType, long CheckerId, string Result,
    string? FailReason, string? Photos, bool RoadTest, DateTime CreatedAt);

public record QcAddResultDto(QcRecordDto Record, long? ReworkWoId, string? ReworkWoNo);

public record VoidCheckDto(long WoId, bool CanVoid, List<string> Blockers);

public record VoidResultDto(long WoId, string Status, string? VoidReason);

public partial class HardRulesAppService
{
    private static readonly string[] CheckTypes = { "self", "mutual", "final" };
    private static readonly Dictionary<string, string> CheckTypeLabels = new()
    {
        ["self"] = "自检", ["mutual"] = "复检", ["final"] = "终检",
    };
    private static readonly string[] ItemStatuses = { "normal", "damaged", "pending" };

    private static int ValidateDimension(string? json, string label)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new DomainException($"{label}环检记录必填");
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                throw new DomainException($"{label}环检记录必须为数组");
            var damaged = 0;
            var idx = 0;
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                idx++;
                if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty("status", out var st)
                    || st.ValueKind != JsonValueKind.String)
                    throw new DomainException($"{label}第 {idx} 项缺少状态");
                var status = st.GetString();
                if (!ItemStatuses.Contains(status))
                    throw new DomainException($"{label}第 {idx} 项状态仅支持 normal/damaged/pending");
                if (status == "damaged") damaged++;
            }
            return damaged;
        }
        catch (JsonException)
        {
            throw new DomainException($"{label}环检记录不是合法 JSON");
        }
    }

    public async Task<InspectionDto> SaveInspectionAsync(long woId, InspectionInput input, CancellationToken ct = default)
    {
        var wo = await hr.GetWorkOrderTrackedAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        var damaged = ValidateDimension(input.ExteriorJson, "外观")
                      + ValidateDimension(input.InteriorJson, "内饰")
                      + ValidateDimension(input.FunctionJson, "功能")
                      + ValidateDimension(input.SafetyJson, "安全");
        var photos = input.Photos?.Where(p => !string.IsNullOrWhiteSpace(p)).ToList() ?? new List<string>();
        if (photos.Count < 8)
            throw new DomainException($"环检照片不少于 8 张（四角+四侧，当前 {photos.Count} 张）");
        if (damaged > 0 && input.DamageCloseupCount < damaged)
            throw new DomainException($"存在 {damaged} 处损伤，必须逐处上传特写照片（当前特写 {input.DamageCloseupCount} 张）");
        if (string.IsNullOrWhiteSpace(input.FuelLevel) || !Regex.IsMatch(input.FuelLevel.Trim(), "^[0-8]/8$"))
            throw new DomainException("油量必须为八分之一刻度（0/8~8/8）");
        if (string.IsNullOrWhiteSpace(input.CustomerStatement))
            throw new DomainException("客户诉求原话必填");

        var inspection = await hr.GetInspectionAsync(woId, ct);
        if (inspection is null)
        {
            inspection = new WorkOrderInspection { WoId = woId };
            await hr.AddInspectionAsync(inspection, ct);
        }
        inspection.ExteriorJson = input.ExteriorJson;
        inspection.InteriorJson = input.InteriorJson;
        inspection.FunctionJson = input.FunctionJson;
        inspection.SafetyJson = input.SafetyJson;
        inspection.PhotoCount = photos.Count;
        inspection.DamageCloseupCount = input.DamageCloseupCount;
        inspection.BelongingsJson = input.BelongingsJson;
        inspection.FuelLevel = input.FuelLevel.Trim();
        inspection.CustomerStatement = input.CustomerStatement.Trim();
        inspection.Completed = true;
        wo.MarkInspectionCompleted(true);
        wo.FuelLevel = inspection.FuelLevel;
        await uow.SaveChangesAsync(ct);
        return ToInspectionDto(inspection);
    }

    public async Task<InspectionDto?> GetInspectionAsync(long woId, CancellationToken ct = default) =>
        await hr.GetInspectionAsync(woId, ct) is { } i ? ToInspectionDto(i) : null;

    public async Task<InspectionDto> SignPoaAsync(long woId, PoaInput input, CancellationToken ct = default)
    {
        var wo = await hr.GetWorkOrderTrackedAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        var inspection = await hr.GetInspectionAsync(woId, ct);
        if (inspection is null)
        {
            inspection = new WorkOrderInspection { WoId = woId };
            await hr.AddInspectionAsync(inspection, ct);
        }
        inspection.SignPoa(input.SignType, input.Signer, input.Signature, input.ScanUrl, DateTime.Now);
        wo.MarkPoaSigned();
        await uow.SaveChangesAsync(ct);
        return ToInspectionDto(inspection);
    }

    public async Task<List<QcRecordDto>> ListQcAsync(long woId, CancellationToken ct = default)
    {
        var rows = await hr.ListQualityAsync(woId, ct);
        return rows.Select(ToQcDto).ToList();
    }

    public async Task<QcAddResultDto> AddQcAsync(long woId, QcInput input, long operatorId,
        CancellationToken ct = default)
    {
        var wo = await hr.GetWorkOrderTrackedAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        if (wo.Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered
            or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException($"工单状态 {WorkOrder.Db(wo.Status)} 不能录入质检");
        if (input.CheckType == "final"
            && (wo.MainTechId == input.CheckerId || wo.Items.Any(i => i.TechId == input.CheckerId)))
            throw new DomainException("终检人不得为施工技师本人");
        var record = WorkOrderQuality.Create(woId, input.CheckType, input.CheckerId, input.Result,
            input.FailReason, input.Photos, input.RoadTest);
        await hr.AddQualityAsync(record, ct);
        await uow.SaveChangesAsync(ct);

        long? reworkId = null;
        string? reworkNo = null;
        if (input.CheckType == "final" && input.Result == "fail")
        {
            var woNo = await woRepo.NextWoNoAsync(ct);
            var rework = WorkOrder.CreateIntake(woNo, WorkOrderType.Rework, wo.CustomerId, wo.VehicleId,
                operatorId, wo.IntakeMileage is > 0 ? wo.IntakeMileage : 1,
                $"返工单：原工单 {wo.WoNo} 终检不合格（{input.FailReason}）", "rework");
            rework.ParentWoId = wo.Id;
            rework.MarkRework();
            rework.TransitionTo(WorkOrderStatus.Working, "rework_created", operatorId,
                $"终检不合格自动生成返工单（原工单 {wo.WoNo}）");
            await woRepo.AddAsync(rework, ct);
            reworkId = rework.Id;
            reworkNo = rework.WoNo;

            if (wo.Status == WorkOrderStatus.Qc)
                wo.TransitionTo(WorkOrderStatus.Working, "qc_fail_rework", operatorId, input.FailReason);
            else if (wo.Status == WorkOrderStatus.Completed)
            {
                wo.TransitionTo(WorkOrderStatus.Qc, "qc_submit", operatorId);
                wo.TransitionTo(WorkOrderStatus.Working, "qc_fail_rework", operatorId, input.FailReason);
            }
            await uow.SaveChangesAsync(ct);
            reworkId = rework.Id;
        }

        return new QcAddResultDto(ToQcDto(record), reworkId, reworkNo);
    }

    public async Task RequireQuoteGateAsync(WorkOrder wo, CancellationToken ct = default)
    {
        var inspection = await hr.GetInspectionAsync(wo.Id, ct);
        if (inspection is null || !inspection.Completed)
            throw new DomainException("工单尚未完成环检，不能进入报价");
        if (!inspection.PoaSigned || !wo.PoaSigned)
            throw new DomainException("委托书尚未签署（电子签字/纸质扫描），不得进入报价");
    }

    public async Task RequirePoaSignedAsync(long woId, CancellationToken ct = default)
    {
        var wo = await hr.GetWorkOrderTrackedAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        var inspection = await hr.GetInspectionAsync(woId, ct);
        if (inspection is null || !inspection.PoaSigned || !wo.PoaSigned)
            throw new DomainException("工单委托书尚未签署（电子签字/纸质扫描），不得进入报价");
    }

    public async Task EnsureQcPassedAsync(long woId, CancellationToken ct = default)
    {
        var records = await hr.ListQualityAsync(woId, ct);
        var missing = new List<string>();
        foreach (var type in CheckTypes)
        {
            var latest = records.Where(r => r.CheckType == type).OrderByDescending(r => r.Id).FirstOrDefault();
            if (latest is null) missing.Add($"缺少{CheckTypeLabels[type]}记录");
            else if (latest.Result != "pass")
                missing.Add($"{CheckTypeLabels[type]}未通过（{latest.FailReason ?? "不合格"}）");
        }
        if (missing.Count > 0)
            throw new DomainException($"三级质检未全部通过，不能进入结算：{string.Join("；", missing)}");
    }

    public async Task<VoidCheckDto> CheckVoidAsync(long woId, CancellationToken ct = default)
    {
        _ = await hr.GetWorkOrderTrackedAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        var blockers = new List<string>();

        var locks = await hr.ListActiveLocksAsync(woId, null, ct);
        if (locks.Count > 0)
            blockers.Add($"存在未释放的锁货记录 {locks.Count} 条（共 {locks.Sum(l => l.Qty)} 件），请先释放锁货");

        var txns = await hr.ListWoMaterialTxnsAsync(woId, ct);
        var issued = txns.Where(t => t.TxnType == StockTxnType.WoIssue).GroupBy(t => t.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(x => Math.Abs(x.QtyChange)));
        var returned = txns.Where(t => t.TxnType == StockTxnType.WoReturn).GroupBy(t => t.PartId)
            .ToDictionary(g => g.Key, g => g.Sum(x => Math.Abs(x.QtyChange)));
        var outstanding = issued.Select(kv => (kv.Key, Qty: kv.Value - returned.GetValueOrDefault(kv.Key)))
            .Where(x => x.Qty > 0).ToList();
        if (outstanding.Count > 0)
            blockers.Add($"存在已领未退材料 {outstanding.Count} 种（合计 {outstanding.Sum(x => x.Qty)} 件），请先退回已领料");

        var settlement = await hr.GetActiveSettlementAsync("work_order", woId, ct);
        if (settlement is not null && settlement.PaidAmount > 0)
            blockers.Add($"已收款 {settlement.PaidAmount} 元（结算单 {settlement.SettleNo}），请先冲销/红冲已收款");

        return new VoidCheckDto(woId, blockers.Count == 0, blockers);
    }

    public async Task<VoidResultDto> VoidAsync(long woId, string reason, long operatorId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("作废原因必填");
        var wo = await hr.GetWorkOrderTrackedAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        if (wo.Status is WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已是终态，不能作废");
        var check = await CheckVoidAsync(woId, ct);
        if (!check.CanVoid)
            throw new DomainException($"作废前置条件未满足：{string.Join("；", check.Blockers)}");
        wo.MarkVoided(reason.Trim(), operatorId);
        await commissionSvc.ReverseForSourceAsync("work_order", wo.Id,
            $"工单 {wo.WoNo} 作废：{reason.Trim()}", operatorId, ct);
        await uow.SaveChangesAsync(ct);
        return new VoidResultDto(wo.Id, WorkOrder.Db(wo.Status), wo.VoidReason);
    }

    private static InspectionDto ToInspectionDto(WorkOrderInspection i) => new(
        i.Id, i.WoId, i.ExteriorJson, i.InteriorJson, i.FunctionJson, i.SafetyJson,
        i.PhotoCount, i.DamageCloseupCount, i.BelongingsJson, i.FuelLevel, i.CustomerStatement,
        i.Completed, i.PoaSigned, i.PoaSignType, i.PoaSigner, i.PoaSignature, i.PoaScanUrl, i.PoaSignedAt);

    private static QcRecordDto ToQcDto(WorkOrderQuality q) => new(
        q.Id, q.WoId, q.CheckType, q.CheckerId, q.Result, q.FailReason, q.Photos, q.RoadTest, q.CreatedAt);
}
