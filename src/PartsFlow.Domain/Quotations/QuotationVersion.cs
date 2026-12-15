using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Quotations;

public class QuotationVersion : BaseEntity
{
    public long QuotationId { get; set; }
    public int VersionNo { get; set; }
    public string SnapshotJson { get; set; } = null!;
    public string Status { get; set; } = "draft";
}
