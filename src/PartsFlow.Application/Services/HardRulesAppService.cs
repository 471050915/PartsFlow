using System.Text.Json;
using System.Text.RegularExpressions;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public partial class HardRulesAppService(
    IHardRulesRepository hr, IWorkOrderRepository woRepo, IQuotationRepository quoteRepo,
    IPartRepository partRepo, ISettlementRepository settleRepo, ISalesOrderRepository soRepo,
    IPurchaseOrderRepository poRepo, IStockRepository stockRepo, IMasterDataRepository masterRepo,
    ICustomerRepository custRepo, IApprovalRepository approvalRepo, IStoreContext store, IUnitOfWork uow,
    CommissionAppService commissionSvc)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private long OperatorId => store.UserId ?? throw new DomainException("缺少 X-Operator-Id 身份头");

    private static string Normalize(string dbValue) =>
        string.Concat(dbValue.Split('_').Select(s => char.ToUpper(s[0]) + s[1..]));

    private static string Json(object value) => JsonSerializer.Serialize(value, JsonOpts);

    private static string? SnapshotString(string? json, string prop)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty(prop, out var el) && el.ValueKind is JsonValueKind.String
            ? el.GetString() : null;
    }

    private static long SnapshotLong(string? json, string prop)
    {
        using var doc = JsonDocument.Parse(json ?? throw new DomainException("审批单缺少快照数据"));
        return doc.RootElement.TryGetProperty(prop, out var el) && el.TryGetInt64(out var v)
            ? v : throw new DomainException($"审批快照缺少 {prop}");
    }

    private static decimal SnapshotDecimal(string? json, string prop)
    {
        using var doc = JsonDocument.Parse(json ?? throw new DomainException("审批单缺少快照数据"));
        return doc.RootElement.TryGetProperty(prop, out var el) && el.TryGetDecimal(out var v)
            ? v : throw new DomainException($"审批快照缺少 {prop}");
    }

    private Task AddAuditAsync(string bizType, long bizId, string? bizNo, string action, string summary,
        string? beforeJson = null, string? afterJson = null)
    {
        return hr.AddAuditAsync(new AuditLog
        {
            BizType = bizType, BizId = bizId, BizNo = bizNo, Action = action, Summary = summary,
            BeforeJson = beforeJson, AfterJson = afterJson, OperatorId = store.UserId,
        });
    }
}
