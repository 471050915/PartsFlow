using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Common;

public class AuditLog : BaseEntity
{
    public string BizType { get; set; } = null!;
    public long BizId { get; set; }
    public string? BizNo { get; set; }
    public string Action { get; set; } = null!;
    public string Summary { get; set; } = null!;
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public long? OperatorId { get; set; }
}

public class SysConfig : BaseEntity
{
    public string ConfigKey { get; set; } = null!;
    public string ConfigValue { get; set; } = null!;
    public string? Remark { get; set; }
}
