using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.WorkOrders;

public class WorkOrderInspection : BaseEntity
{
    public long WoId { get; set; }
    public string? ExteriorJson { get; set; }
    public string? InteriorJson { get; set; }
    public string? FunctionJson { get; set; }
    public string? SafetyJson { get; set; }
    public int PhotoCount { get; set; }
    public int DamageCloseupCount { get; set; }
    public string? BelongingsJson { get; set; }
    public string? FuelLevel { get; set; }
    public string? CustomerStatement { get; set; }
    public bool Completed { get; set; }
    public string? PoaSignType { get; set; }
    public string? PoaSigner { get; set; }
    public string? PoaSignature { get; set; }
    public string? PoaScanUrl { get; set; }
    public DateTime? PoaSignedAt { get; set; }
    public bool PoaSigned => PoaSignedAt is not null;

    public void SignPoa(string signType, string signer, string? signature, string? scanUrl, DateTime now)
    {
        if (signType is not ("electronic" or "scan"))
            throw new DomainException("委托书签署方式仅支持 electronic（电子签字）或 scan（纸质扫描）");
        if (string.IsNullOrWhiteSpace(signer)) throw new DomainException("委托书签署人必填");
        if (signType == "electronic" && string.IsNullOrWhiteSpace(signature))
            throw new DomainException("电子签字必须提供签字数据");
        if (signType == "scan" && string.IsNullOrWhiteSpace(scanUrl))
            throw new DomainException("纸质委托书必须上传扫描件");
        PoaSignType = signType;
        PoaSigner = signer.Trim();
        PoaSignature = signature;
        PoaScanUrl = scanUrl;
        PoaSignedAt = now;
    }
}

/// 三级质检记录（append-only，表无 updated/deleted 列）
public class WorkOrderQuality : BaseEntity
{
    public long WoId { get; set; }
    public string CheckType { get; set; } = null!; // self/mutual/final
    public long CheckerId { get; set; }
    public string Result { get; set; } = null!; // pass/fail
    public string? FailReason { get; set; }
    public string? Photos { get; set; }
    public bool RoadTest { get; set; }

    public static WorkOrderQuality Create(long woId, string checkType, long checkerId, string result,
        string? failReason, string? photosJson, bool roadTest)
    {
        if (checkType is not ("self" or "mutual" or "final"))
            throw new DomainException("质检类型仅支持 self（自检）/ mutual（复检）/ final（终检）");
        if (result is not ("pass" or "fail"))
            throw new DomainException("质检结果仅支持 pass / fail");
        if (result == "fail" && string.IsNullOrWhiteSpace(failReason))
            throw new DomainException("质检不合格必须填写不合格原因");
        return new WorkOrderQuality
        {
            WoId = woId, CheckType = checkType, CheckerId = checkerId,
            Result = result, FailReason = failReason?.Trim(), Photos = photosJson, RoadTest = roadTest,
        };
    }
}
