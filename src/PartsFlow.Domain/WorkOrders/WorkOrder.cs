using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.WorkOrders;

public class WorkOrder : BaseEntity
{
    public string WoNo { get; private set; } = null!;
    public WorkOrderType WoType { get; private set; }
    public WorkOrderStatus Status { get; private set; }
    public long CustomerId { get; private set; }
    public long VehicleId { get; private set; }
    public long? SaId { get; set; }
    public long? MainTechId { get; set; }
    public string Source { get; set; } = "walkin";
    public int? IntakeMileage { get; set; }
    public string? FuelLevel { get; set; }
    public string? FaultDesc { get; set; }
    public string? Diagnosis { get; set; }
    public string Urgency { get; set; } = "normal";
    public bool WarrantyFlag { get; set; }
    public DateTime? PromiseDeliverAt { get; set; }
    public DateTime? ActualDeliverAt { get; set; }
    public long? InsurerId { get; set; }
    public string? ClaimNo { get; set; }
    public decimal? LossAssessAmount { get; set; }
    public string? LossOverBearer { get; set; }
    public string? Salvage { get; set; }
    public long? ParentWoId { get; set; }
    public long? QuotationId { get; set; }
    public decimal DiscountAmount { get; set; }
    public string OldPartChoice { get; set; } = "store_recycle";
    public long? SettlementId { get; set; }
    public string? SuspendReason { get; set; }
    public string? Remark { get; set; }
    public bool InspectionCompleted { get; private set; }
    public bool PoaSigned { get; private set; }
    public bool ReworkFlag { get; private set; }
    public string? VoidReason { get; private set; }

    private readonly List<WorkOrderItem> _items = new();
    public IReadOnlyCollection<WorkOrderItem> Items => _items;

    private readonly List<WorkOrderStatusLog> _statusLogs = new();
    public IReadOnlyCollection<WorkOrderStatusLog> StatusLogs => _statusLogs;

    private WorkOrder() { }

    public static WorkOrder CreateIntake(
        string woNo, WorkOrderType type, long customerId, long vehicleId,
        long operatorId, int? intakeMileage = null, string? faultDesc = null, string source = "walkin")
    {
        if (intakeMileage is null or <= 0)
            throw new DomainException("接车里程必填");
        var wo = new WorkOrder
        {
            WoNo = woNo,
            WoType = type,
            CustomerId = customerId,
            VehicleId = vehicleId,
            SaId = operatorId,
            IntakeMileage = intakeMileage,
            FaultDesc = faultDesc,
            Source = source,
            Status = WorkOrderStatus.Created,
        };
        wo.Log(null, WorkOrderStatus.Created, "intake", operatorId, null);
        return wo;
    }

    public void TransitionTo(WorkOrderStatus to, string action, long operatorId, string? remark = null)
    {
        if (!WorkOrderStateMachine.CanTransition(Status, to))
            throw new DomainException($"工单状态不允许从 {Db(Status)} 流转到 {Db(to)}");

        if (to == WorkOrderStatus.Working &&
            _items.Any(i => i.ItemSource != WorkOrderItemSource.Intake
                         && i.ConfirmStatus != WorkOrderConfirmStatus.Confirmed
                         && i.Status != WorkOrderItemStatus.Cancelled))
            throw new DomainException("存在未经客户确认的增项，不得施工");

        var from = Status;
        Status = to;
        if (!WorkOrderStateMachine.Suspended.Contains(to))
            SuspendReason = null;
        if (to == WorkOrderStatus.Delivered)
            ActualDeliverAt = DateTime.Now;
        Log(from, to, action, operatorId, remark);
    }

    public void MarkInspectionCompleted(bool completed)
    {
        if (Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已结束，不能修改环检");
        InspectionCompleted = completed;
    }

    public void MarkPoaSigned()
    {
        if (Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已结束，不能修改委托书");
        PoaSigned = true;
    }

    public void MarkRework()
    {
        ReworkFlag = true;
    }

    /// 红冲重开：已结算工单回到待结算（原结算单留痕），重新生成结算单
    public void ReopenForResettlement(long operatorId, string reason)
    {
        if (Status != WorkOrderStatus.Settled)
            throw new DomainException($"只有已结算工单可红冲重开（当前 {Db(Status)}）");
        var from = Status;
        Status = WorkOrderStatus.Settling;
        SettlementId = null;
        Log(from, Status, "red_flush_reopen", operatorId, reason);
    }

    public void MarkVoided(string reason, long operatorId)
    {
        if (Status is WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已是终态");
        var from = Status;
        Status = WorkOrderStatus.Cancelled;
        VoidReason = reason;
        Log(from, Status, "void", operatorId, reason);
    }

    public void Suspend(WorkOrderStatus to, string reason, long operatorId)
    {
        if (!WorkOrderStateMachine.Suspended.Contains(to))
            throw new DomainException($"{Db(to)} 不是挂起状态");
        TransitionTo(to, "suspend", operatorId, reason);
        SuspendReason = reason;
    }

    public WorkOrderItem AddItem(WorkOrderItemType itemType, long? refId, string itemName,
        decimal qty, decimal unitPrice, string? qualityGrade = null, decimal discountRate = 100m, long? techId = null)
    {
        if (Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已结算/关闭，不能再添加明细");
        var item = WorkOrderItem.CreateIntakeItem(itemType, refId, itemName, qty, unitPrice, qualityGrade, discountRate, techId);
        _items.Add(item);
        return item;
    }

    public WorkOrderItem AddOnItem(WorkOrderItemType itemType, long? refId, string itemName,
        decimal qty, decimal unitPrice, long operatorId, string? qualityGrade = null)
    {
        var item = WorkOrderItem.CreateAddOnItem(itemType, refId, itemName, qty, unitPrice, qualityGrade);
        _items.Add(item);
        TransitionTo(WorkOrderStatus.Adding, "add_on", operatorId, $"增项：{itemName}");
        SuspendReason = $"增项待客户确认：{itemName}";
        return item;
    }

    public void ConfirmAddOn(long itemId, string evidenceJson, long operatorId)
    {
        var item = _items.FirstOrDefault(i => i.Id == itemId || i.TempKey == itemId)
            ?? throw new DomainException("增项明细不存在");
        item.Confirm(evidenceJson);
        if (!_items.Any(i => i.ItemSource != WorkOrderItemSource.Intake
                         && i.ConfirmStatus == WorkOrderConfirmStatus.Pending
                         && i.Status != WorkOrderItemStatus.Cancelled))
            TransitionTo(WorkOrderStatus.Working, "add_on_confirmed", operatorId);
    }

    public void ApplyDiscount(decimal amount)
    {
        if (Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已结束，不能再调整整单优惠");
        if (amount < 0) throw new DomainException("优惠金额不能为负");
        if (amount >= GrossAmount) throw new DomainException($"优惠金额不能大于等于应收总额（{GrossAmount}）");
        DiscountAmount = amount;
    }

    public decimal PartsAmount => SumByType(WorkOrderItemType.Part);
    public decimal LaborAmount => SumByType(WorkOrderItemType.Labor);
    public decimal AuxAmount => SumByType(WorkOrderItemType.AuxMaterial);
    public decimal ManageAmount => SumByType(WorkOrderItemType.ManageFee);
    public decimal OtherAmount => SumByType(WorkOrderItemType.Other) + SumByType(WorkOrderItemType.Outsource);
    public decimal GrossAmount => PartsAmount + LaborAmount + AuxAmount + ManageAmount + OtherAmount;
    public decimal TotalAmount => GrossAmount - DiscountAmount;

    public decimal ManageFeeRate => GrossAmount > 0 ? Math.Round(ManageAmount / GrossAmount * 100, 2) : 0m;

    public void CheckManageFeeCap(decimal capPercent = 10m)
    {
        if (ManageFeeRate > capPercent)
            throw new DomainException($"管理费占比 {ManageFeeRate}% 超过上限 {capPercent}%，需店长审批");
    }

    public decimal? LossVarianceRate =>
        LossAssessAmount is > 0
            ? Math.Round((TotalAmount - LossAssessAmount.Value) / LossAssessAmount.Value * 100, 2)
            : null;

    public const decimal LossVarianceWarnPercent = 3m;

    private static readonly string[] LossBearers = { "store", "customer", "supplement" };

    public void RegisterClaim(long insurerId, string claimNo, decimal? lossAssessAmount,
        string? lossOverBearer, string? salvageJson, long operatorId)
    {
        if (WoType != WorkOrderType.Insurance)
            throw new DomainException("仅理赔工单可以登记保险立案");
        if (insurerId <= 0) throw new DomainException("必须选择保险公司");
        if (string.IsNullOrWhiteSpace(claimNo)) throw new DomainException("报案号必填");
        if (lossAssessAmount is <= 0) throw new DomainException("定损金额必须大于 0");
        if (lossOverBearer is not null && !LossBearers.Contains(lossOverBearer))
            throw new DomainException($"未知差异承担方：{lossOverBearer}");

        InsurerId = insurerId;
        ClaimNo = claimNo.Trim();
        if (lossAssessAmount.HasValue) LossAssessAmount = lossAssessAmount;
        LossOverBearer = lossOverBearer;
        if (salvageJson is not null) Salvage = salvageJson;
        if (lossAssessAmount.HasValue && Status == WorkOrderStatus.Quoted)
            TransitionTo(WorkOrderStatus.LossAssessed, "loss_assess", operatorId,
                $"定损金额 {lossAssessAmount.Value:0.##}");
    }

    public void CheckLossVariance()
    {
        if (LossAssessAmount is not > 0) return;
        var rate = LossVarianceRate ?? 0;
        if (Math.Abs(rate) > LossVarianceWarnPercent && string.IsNullOrWhiteSpace(LossOverBearer))
            throw new DomainException(
                $"理赔误差率 {rate}% 超过 {LossVarianceWarnPercent}%，必须登记差异承担方（门店自担/车主自补/追加定损）后才能结算");
    }

    private decimal SumByType(WorkOrderItemType type) =>
        _items.Where(i => i.ItemType == type && i.Status != WorkOrderItemStatus.Cancelled)
              .Sum(i => i.LineAmount);

    private void Log(WorkOrderStatus? from, WorkOrderStatus to, string action, long operatorId, string? remark) =>
        _statusLogs.Add(new WorkOrderStatusLog
        {
            FromStatus = from.HasValue ? Db(from.Value) : null,
            ToStatus = Db(to),
            Action = action,
            OperatorId = operatorId,
            Remark = remark,
        });

    public static string Db(Enum e) =>
        System.Text.RegularExpressions.Regex
            .Replace(e.ToString(), "(?<=[a-z0-9])(?=[A-Z])", "_").ToLowerInvariant();
}
