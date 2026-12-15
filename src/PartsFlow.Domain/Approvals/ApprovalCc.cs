using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Approvals;

public class ApprovalCc : BaseEntity
{
    public long ApprovalId { get; set; }
    public long UserId { get; set; }
    public DateTime? ReadAt { get; set; }
}
