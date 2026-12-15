using PartsFlow.Domain.Common;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Domain.Quotations;

public enum QuotationStatus { Draft, Sent, Confirmed, Rejected, Expired, Converted }

public class Quotation : BaseEntity
{
    public string QuoteNo { get; private set; } = null!;
    public long CustomerId { get; private set; }
    public long VehicleId { get; private set; }
    public long? InsurerId { get; private set; }
    public QuotationStatus Status { get; private set; } = QuotationStatus.Draft;
    public DateOnly? ValidUntil { get; set; }
    public long? WoId { get; private set; }
    public long? SourceWoId { get; private set; }
    public string? ConfirmEvidence { get; private set; }
    public int Version { get; private set; } = 1;
    public int? ConfirmedVersion { get; private set; }
    public long? ConfirmedBy { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }

    private readonly List<QuotationItem> _items = new();
    public IReadOnlyCollection<QuotationItem> Items => _items;

    private Quotation() { }

    public static Quotation Create(string quoteNo, long customerId, long vehicleId, long? insurerId = null,
        DateOnly? validUntil = null)
    {
        return new Quotation
        {
            QuoteNo = quoteNo, CustomerId = customerId, VehicleId = vehicleId,
            InsurerId = insurerId, ValidUntil = validUntil,
        };
    }

    public QuotationItem AddItem(WorkOrderItemType itemType, long? refId, string itemName,
        decimal qty, decimal unitPrice, string? qualityGrade = null, decimal? stdHours = null,
        decimal discountRate = 100m, bool lossAssessFlag = false)
    {
        if (Status != QuotationStatus.Draft)
            throw new DomainException("只有草稿状态的报价单可以修改明细");
        var item = QuotationItem.Create(itemType, refId, itemName, qty, unitPrice, qualityGrade, stdHours, discountRate, lossAssessFlag);
        _items.Add(item);
        return item;
    }

    public void SetSourceWorkOrder(long woId) => SourceWoId = woId;

    public void ClearItems()
    {
        if (Status != QuotationStatus.Draft)
            throw new DomainException("只有草稿状态的报价单可以修改明细");
        _items.Clear();
    }

    public void IncrementVersion()
    {
        if (Status != QuotationStatus.Draft)
            throw new DomainException("只有草稿状态的报价单可以修改（历史版本只读）");
        Version++;
    }

    public void Send()
    {
        if (Status != QuotationStatus.Draft)
            throw new DomainException("只有草稿状态的报价单可以发送");
        if (_items.Count == 0)
            throw new DomainException("报价单没有明细，不能发送");
        Status = QuotationStatus.Sent;
    }

    public void Confirm(string evidenceJson, DateTime now, long? confirmedBy = null)
    {
        if (Status != QuotationStatus.Sent)
            throw new DomainException("只有已发送的报价单可以确认");
        if (string.IsNullOrWhiteSpace(evidenceJson))
            throw new DomainException("报价确认必须留存证据（客户签字/微信确认，合规保存3年）");
        if (ValidUntil.HasValue && DateOnly.FromDateTime(now) > ValidUntil.Value)
        {
            Status = QuotationStatus.Expired;
            throw new DomainException($"报价单已过有效期（{ValidUntil.Value:yyyy-MM-dd}），请重新报价");
        }
        Status = QuotationStatus.Confirmed;
        ConfirmEvidence = evidenceJson;
        ConfirmedVersion = Version;
        ConfirmedBy = confirmedBy;
        ConfirmedAt = now;
    }

    public void Reject(string reason)
    {
        if (Status != QuotationStatus.Sent)
            throw new DomainException("只有已发送的报价单可以作废/拒绝");
        Status = QuotationStatus.Rejected;
        ConfirmEvidence = reason;
    }

    public WorkOrder ToWorkOrder(string woNo, WorkOrderType woType, int intakeMileage, long operatorId)
    {
        if (Status != QuotationStatus.Confirmed)
            throw new DomainException("只有客户已确认的报价单可以转工单");
        var wo = WorkOrder.CreateIntake(woNo, woType, CustomerId, VehicleId, operatorId, intakeMileage);
        wo.QuotationId = Id;
        wo.InsurerId = InsurerId;
        // 报价单明细逐行复制为工单快照
        foreach (var q in _items)
        {
            var item = wo.AddItem(q.ItemType, q.RefId, q.ItemName, q.Qty, q.UnitPrice,
                q.QualityGrade, q.DiscountRate);
            item.StdHours = q.StdHours;
            item.LossAssessFlag = q.LossAssessFlag;
        }
        // 客户已在报价单上确认，直接进入施工
        wo.TransitionTo(WorkOrderStatus.Working, "quote_converted", operatorId, $"由报价单 {QuoteNo} 转换");
        return wo;
    }

    public void MarkConverted(long woId)
    {
        if (Status != QuotationStatus.Confirmed)
            throw new DomainException("报价单未确认，不能标记为已转换");
        Status = QuotationStatus.Converted;
        WoId = woId;
    }

    public decimal PartsAmount => SumByType(WorkOrderItemType.Part);
    public decimal LaborAmount => SumByType(WorkOrderItemType.Labor);
    public decimal AuxAmount => SumByType(WorkOrderItemType.AuxMaterial);
    public decimal ManageAmount => SumByType(WorkOrderItemType.ManageFee);
    public decimal OtherAmount => SumByType(WorkOrderItemType.Other) + SumByType(WorkOrderItemType.Outsource);
    public decimal TotalAmount => PartsAmount + LaborAmount + AuxAmount + ManageAmount + OtherAmount;

    public decimal ManageFeeRate => TotalAmount > 0 ? Math.Round(ManageAmount / TotalAmount * 100, 2) : 0m;

    public void CheckManageFeeCap(decimal capPercent = 10m)
    {
        if (InsurerId is null) return; // 管理费上限仅约束理赔报价
        if (ManageFeeRate > capPercent)
            throw new DomainException($"理赔报价管理费占比 {ManageFeeRate}% 超过上限 {capPercent}%，需店长审批");
    }

    private decimal SumByType(WorkOrderItemType type) =>
        _items.Where(i => i.ItemType == type).Sum(i => i.LineAmount);
}
