using System.Text.Json;
using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Approvals;

public enum ApprovalStatus { Pending, Approved, Rejected, Cancelled }

public class ApprovalStepInfo
{
    public int Step { get; set; }
    public string RoleCode { get; set; } = null!;
    public string Status { get; set; } = "pending";
    public long? ApproverId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? Comment { get; set; }
}

public class ApprovalLog : BaseEntity
{
    public string BizType { get; private set; } = null!;
    public long BizId { get; private set; }
    public string? BizNo { get; private set; }
    public string Summary { get; private set; } = null!;
    public string? SnapshotJson { get; private set; }
    public string Reason { get; private set; } = null!;
    public decimal? Amount { get; private set; }
    public string ChainJson { get; private set; } = null!;
    public int CurrentStep { get; private set; } = 1;
    public ApprovalStatus Status { get; private set; } = ApprovalStatus.Pending;
    public long RequesterId { get; private set; }
    public DateTime? ConsumedAt { get; private set; }

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private ApprovalLog() { }

    public static ApprovalLog Submit(string bizType, long bizId, string? bizNo, string summary, string reason,
        decimal? amount, IReadOnlyList<string> roleChain, string? snapshotJson, long requesterId)
    {
        if (roleChain.Count == 0) throw new DomainException("审批链不能为空");
        var chain = roleChain.Select((r, i) => new ApprovalStepInfo { Step = i + 1, RoleCode = r }).ToList();
        return new ApprovalLog
        {
            BizType = bizType, BizId = bizId, BizNo = bizNo, Summary = summary, Reason = reason,
            Amount = amount, ChainJson = JsonSerializer.Serialize(chain, JsonOpts),
            SnapshotJson = snapshotJson, RequesterId = requesterId,
        };
    }

    public List<ApprovalStepInfo> Chain =>
        JsonSerializer.Deserialize<List<ApprovalStepInfo>>(ChainJson, JsonOpts)!;

    public string CurrentRoleCode => Chain[CurrentStep - 1].RoleCode;
    public int StepCount => Chain.Count;

    public void ApproveStep(long approverId, string? comment, DateTime now)
    {
        if (Status != ApprovalStatus.Pending)
            throw new DomainException($"审批单状态 {Db(Status)} 不可再审批");
        var chain = Chain;
        var step = chain[CurrentStep - 1];
        step.Status = "approved";
        step.ApproverId = approverId;
        step.DecidedAt = now;
        step.Comment = comment;
        if (CurrentStep >= chain.Count) Status = ApprovalStatus.Approved;
        else CurrentStep++;
        ChainJson = JsonSerializer.Serialize(chain, JsonOpts);
    }

    public void RejectStep(long approverId, string? comment, DateTime now)
    {
        if (Status != ApprovalStatus.Pending)
            throw new DomainException($"审批单状态 {Db(Status)} 不可再审批");
        var chain = Chain;
        var step = chain[CurrentStep - 1];
        step.Status = "rejected";
        step.ApproverId = approverId;
        step.DecidedAt = now;
        step.Comment = comment;
        Status = ApprovalStatus.Rejected;
        ChainJson = JsonSerializer.Serialize(chain, JsonOpts);
    }

    /// 业务动作（低于底价发送/超限挂账）使用已通过的审批单时打标，防止一单多用
    public void MarkConsumed(DateTime now)
    {
        if (Status != ApprovalStatus.Approved)
            throw new DomainException("审批单未通过，不能用于业务动作");
        if (ConsumedAt is not null)
            throw new DomainException("审批单已被使用，不能重复使用");
        ConsumedAt = now;
    }

    private static string Db(Enum e) => WorkOrders.WorkOrder.Db(e);
}
