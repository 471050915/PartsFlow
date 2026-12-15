using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Approvals;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.MemberCards;
using PartsFlow.Domain.Quotations;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record ApprovalDto(long Id, string BizType, long BizId, string? BizNo, string Summary, string Reason,
    string? SnapshotJson, decimal? Amount, string Status, int CurrentStep, int StepCount, string CurrentRole,
    long RequesterId, string? ConsumedAt, string ChainJson, string CreatedAt);

public record SubmitResultDto(string Result, long? ApprovalId, string? Message = null);

public record FloorViolation(string ItemName, decimal EffectivePrice, decimal FloorPrice);

/// 低价报价守卫：配件行折后单价 < 最低售价（无价格政策时回退采购底价）视为突破底价
public static class QuoteFloorGuard
{
    public static async Task<List<FloorViolation>> FindAsync(Quotation q, IPartRepository partRepo,
        IMasterDataRepository masterRepo, CancellationToken ct = default)
    {
        var list = new List<FloorViolation>();
        var partItems = q.Items.Where(i => i.ItemType == WorkOrderItemType.Part && i.RefId is not null).ToList();
        if (partItems.Count == 0) return list;
        var partIds = partItems.Select(i => i.RefId!.Value).Distinct().ToList();
        var prices = await masterRepo.GetEffectivePartPricesAsync(partIds, q.StoreId,
            DateOnly.FromDateTime(DateTime.Today), ct);
        foreach (var item in partItems)
        {
            prices.TryGetValue(item.RefId!.Value, out var policy);
            decimal? floor = policy?.MinSalePrice;
            if (floor is null)
            {
                var part = await partRepo.GetByIdAsync(item.RefId!.Value, ct);
                floor = part?.PurchasePrice;
            }
            if (floor is not decimal floorPrice) continue;
            var effective = Math.Round(item.UnitPrice * item.DiscountRate / 100m, 2);
            if (effective < floorPrice)
                list.Add(new FloorViolation(item.ItemName, effective, floorPrice));
        }
        return list;
    }
}

public class ApprovalAppService(
    IApprovalRepository approvalRepo, IWorkOrderRepository woRepo, IQuotationRepository quoteRepo,
    IPartRepository partRepo, ISettlementRepository settleRepo, ICustomerRepository custRepo,
    IMemberCardRepository cardRepo, IStockRepository stockRepo, IMasterDataRepository masterRepo,
    IUnitOfWork uow, HardRulesAppService hard)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    // ===== 提交（6 项 △） =====

    public async Task<ApprovalDto> SubmitQuotationPriceAsync(long quotationId, string reason, long requesterId,
        CancellationToken ct = default)
    {
        var q = await quoteRepo.GetWithItemsAsync(quotationId, ct)
            ?? throw new DomainException($"报价单 {quotationId} 不存在");
        var violations = await QuoteFloorGuard.FindAsync(q, partRepo, masterRepo, ct);
        if (violations.Count == 0)
            throw new DomainException("没有低于最低售价（底价）的配件明细，无需审批");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("低价原因必填");
        if (await approvalRepo.HasPendingAsync("quotation_price", q.Id, ct))
            throw new DomainException("该报价单已有待审批的低价申请");

        var log = ApprovalLog.Submit("quotation_price", q.Id, q.QuoteNo,
            $"报价单 {q.QuoteNo} 低价申请：{violations.Count} 项低于最低售价（底价）",
            reason, null, new[] { "manager" },
            JsonSerializer.Serialize(new { violations }, JsonOpts), requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<SubmitResultDto> SubmitWoDiscountAsync(long woId, decimal discountAmount, string reason,
        long requesterId, CancellationToken ct = default)
    {
        var wo = await woRepo.GetWithItemsAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        if (wo.Status is WorkOrderStatus.Settled or WorkOrderStatus.Delivered
            or WorkOrderStatus.Closed or WorkOrderStatus.Cancelled)
            throw new DomainException("工单已结束，不能调整整单优惠");
        if (discountAmount <= 0) throw new DomainException("优惠金额必须大于0");
        if (discountAmount >= wo.GrossAmount)
            throw new DomainException($"优惠金额不能大于等于应收总额（{wo.GrossAmount}）");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("优惠原因必填");

        var cap = Math.Round(wo.GrossAmount * 0.10m, 2);
        if (discountAmount <= cap)
        {
            wo.ApplyDiscount(discountAmount);
            await uow.SaveChangesAsync(ct);
            return new SubmitResultDto("applied", null, $"未超上限（{cap}），已直接生效");
        }

        if (await approvalRepo.HasPendingAsync("wo_discount", wo.Id, ct))
            throw new DomainException("该工单已有待审批的优惠申请");
        var estimatedCost = 0m;
        foreach (var item in wo.Items.Where(i => i.ItemType == WorkOrderItemType.Part && i.RefId is not null))
        {
            var part = await partRepo.GetByIdAsync(item.RefId!.Value, ct);
            estimatedCost += (part?.PurchasePrice ?? 0m) * item.Qty;
        }
        var grossProfit = wo.GrossAmount - estimatedCost;
        var afterProfit = wo.GrossAmount - discountAmount - estimatedCost;
        var log = ApprovalLog.Submit("wo_discount", wo.Id, wo.WoNo,
            $"工单 {wo.WoNo} 整单优惠 {discountAmount} 元超限（上限 {cap}）",
            reason, discountAmount, new[] { "manager" },
            JsonSerializer.Serialize(new
            {
                gross = wo.GrossAmount, discount = discountAmount, cap,
                estimatedCost, grossProfit,
                grossMarginRate = wo.GrossAmount > 0 ? Math.Round(grossProfit / wo.GrossAmount * 100m, 2) : 0m,
                afterDiscountProfit = afterProfit,
            }, JsonOpts),
            requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return new SubmitResultDto("pending_approval", log.Id, "超过10%上限，已提交店长审批");
    }

    public async Task<ApprovalDto> SubmitSettlementAdjustAsync(long settlementId, decimal newAmount, string reason,
        long requesterId, CancellationToken ct = default)
    {
        var s = await settleRepo.GetWithPaymentsAsync(settlementId, ct)
            ?? throw new DomainException($"结算单 {settlementId} 不存在");
        if (s.Status is SettlementStatus.Paid or SettlementStatus.Closed)
            throw new DomainException("结算单已完成，不能修改金额");
        if (newAmount < 0) throw new DomainException("结算金额不能为负");
        if (newAmount < s.PaidAmount)
            throw new DomainException($"新金额不能低于已收金额（已收 {s.PaidAmount}）");
        if (newAmount == s.Amount) throw new DomainException("新金额与当前金额相同");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("修改原因必填");
        if (await approvalRepo.HasPendingAsync("settlement_amount", s.Id, ct))
            throw new DomainException("该结算单已有待审批的改价申请");

        var log = ApprovalLog.Submit("settlement_amount", s.Id, s.SettleNo,
            $"结算单 {s.SettleNo} 修改金额 {s.Amount} → {newAmount}",
            reason, newAmount, new[] { "manager" },
            JsonSerializer.Serialize(new { oldAmount = s.Amount, newAmount, paid = s.PaidAmount }, JsonOpts),
            requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<ApprovalDto> SubmitCreditAsync(long settlementId, string reason, long requesterId,
        CancellationToken ct = default)
    {
        var s = await settleRepo.GetWithPaymentsAsync(settlementId, ct)
            ?? throw new DomainException($"结算单 {settlementId} 不存在");
        if (s.Status is not (SettlementStatus.Unpaid or SettlementStatus.Partial))
            throw new DomainException("当前状态不允许挂账申请");
        var customer = await custRepo.GetByIdAsync(s.CustomerId, ct)
            ?? throw new DomainException("结算单客户不存在");
        var creditAmount = s.CreditAmount;
        if (creditAmount <= 0) throw new DomainException("暂无未收金额，无需挂账");
        var openAr = await settleRepo.GetCustomerOpenCreditAsync(s.CustomerId, ct);
        if (openAr + creditAmount <= customer.CreditLimit)
            throw new DomainException("未超出信用额度，可直接挂账，无需审批");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("挂账原因必填");
        if (await approvalRepo.HasPendingAsync("credit", s.Id, ct))
            throw new DomainException("该结算单已有待审批的挂账申请");
        var oldestCreditDays = await hard.GetOldestCreditDaysAsync(s.CustomerId, ct);

        var log = ApprovalLog.Submit("credit", s.Id, s.SettleNo,
            $"结算单 {s.SettleNo} 超信用额度挂账（额度 {customer.CreditLimit}，已挂 {openAr}，本单 {creditAmount}）",
            reason, creditAmount, new[] { "manager" },
            JsonSerializer.Serialize(new
            {
                customerName = customer.Name, creditLimit = customer.CreditLimit, openAr, creditAmount,
                oldestCreditDays = oldestCreditDays ?? 0,
                overLimit = Math.Round(openAr + creditAmount - customer.CreditLimit, 2),
            }, JsonOpts),
            requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<ApprovalDto> SubmitCardRefundAsync(string cardNo, string reason, long requesterId,
        CancellationToken ct = default)
    {
        var card = await cardRepo.GetByCardNoAsync(cardNo, ct)
            ?? throw new DomainException($"卡 {cardNo} 不存在");
        var template = card.Template ?? throw new DomainException("卡模板未配置");
        if (card.Status == CardStatus.Refunded) throw new DomainException("该卡已退卡");
        var refund = card.CalcRefund(template);
        if (refund <= 0) throw new DomainException("按退卡规则折算退款金额为0，无需退款");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("退卡原因必填");
        if (await approvalRepo.HasPendingAsync("card_refund", card.Id, ct))
            throw new DomainException("该卡已有待审批的退卡申请");

        var log = ApprovalLog.Submit("card_refund", card.Id, card.CardNo,
            $"退卡退款 {card.CardNo}：折算应退 {refund} 元",
            reason, refund, new[] { "finance", "manager" },
            JsonSerializer.Serialize(new
            {
                cardNo = card.CardNo,
                cardType = WorkOrder.Db(template.CardType),
                totalTimes = template.TotalTimes,
                remainTimes = card.RemainTimes(template),
                salePrice = template.SalePrice,
                refund,
                refundRule = template.RefundRule,
            }, JsonOpts),
            requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<ApprovalDto> SubmitStockAdjustAsync(long partId, long? warehouseId, decimal newQty,
        string reason, long requesterId, CancellationToken ct = default)
    {
        var part = await partRepo.GetByIdAsync(partId, ct) ?? throw new DomainException($"配件 {partId} 不存在");
        if (part.SerialManaged)
            throw new DomainException("序列号件不支持数量调整，请走采购入库或序列号登记");
        var whId = warehouseId ?? await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未指定仓库且无默认仓");
        var stock = await stockRepo.GetAsync(whId, partId, ct);
        var oldQty = stock?.Qty ?? 0;
        if (newQty < 0) throw new DomainException("目标数量不能为负");
        if (newQty == oldQty) throw new DomainException("目标数量与当前库存一致，无需调整");
        if (stock is not null && newQty < stock.LockedQty)
            throw new DomainException($"目标数量不能低于锁定量（{stock.LockedQty}）");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("调整原因必填");
        if (await approvalRepo.HasPendingAsync("stock_adjust", partId, ct))
            throw new DomainException("该配件已有待审批的库存调整申请");

        var log = ApprovalLog.Submit("stock_adjust", partId,
            $"{part.PartNo}@{await WarehouseLabelAsync(whId, ct)}",
            $"库存调整 {part.Name}：{oldQty} → {newQty}",
            reason, null, new[] { "manager" },
            JsonSerializer.Serialize(new
            {
                partId, partName = part.Name, warehouseId = whId, oldQty, newQty,
            }, JsonOpts),
            requesterId);
        await approvalRepo.AddAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    // ===== 审批 / 驳回 =====

    public async Task<ApprovalDto> ApproveAsync(long approvalId, long approverId, string? comment,
        CancellationToken ct = default)
    {
        var log = await approvalRepo.GetAsync(approvalId, ct)
            ?? throw new DomainException($"审批单 {approvalId} 不存在");
        await EnsureStepRoleAsync(log, approverId, ct);

        var isFinal = log.CurrentStep >= log.StepCount;
        if (isFinal) await ExecuteAsync(log, approverId, ct); // 业务动作先执行，失败则整单不落库
        log.ApproveStep(approverId, comment, DateTime.Now);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<ApprovalDto> RejectAsync(long approvalId, long approverId, string? comment,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(comment)) throw new DomainException("驳回意见必填");
        var log = await approvalRepo.GetAsync(approvalId, ct)
            ?? throw new DomainException($"审批单 {approvalId} 不存在");
        await EnsureStepRoleAsync(log, approverId, ct);
        log.RejectStep(approverId, comment.Trim(), DateTime.Now);
        await hard.OnApprovalRejectedAsync(log, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<List<ApprovalDto>> GetPendingAsync(string? bizType, CancellationToken ct = default) =>
        (await approvalRepo.ListPendingAsync(bizType, ct)).Select(ToDto).ToList();

    public async Task<ApprovalDto?> GetAsync(long id, CancellationToken ct = default) =>
        await approvalRepo.GetAsync(id, ct) is { } log ? ToDto(log) : null;

    // ===== 终审通过后执行 =====

    private async Task ExecuteAsync(ApprovalLog log, long approverId, CancellationToken ct)
    {
        // 阶段4 新增审批类型及盘点差异审批交由 HardRulesAppService 执行
        if (log.BizType is "purchase" or "transfer" or "void_redflush" or "price_adjust"
            or "customer_merge" or "refund" or "purchase_mismatch" or "commission_rule"
            || (log.BizType == "stock_adjust" && IsStocktakeSnapshot(log.SnapshotJson)))
        {
            await hard.ExecuteApprovalAsync(log, approverId, ct);
            return;
        }
        switch (log.BizType)
        {
            case "wo_discount":
            {
                var wo = await woRepo.GetWithItemsAsync(log.BizId, ct)
                    ?? throw new DomainException($"工单 {log.BizId} 不存在");
                wo.ApplyDiscount(log.Amount ?? throw new DomainException("审批单缺少优惠金额"));
                break;
            }
            case "settlement_amount":
            {
                var s = await settleRepo.GetWithPaymentsAsync(log.BizId, ct)
                    ?? throw new DomainException($"结算单 {log.BizId} 不存在");
                s.AdjustAmount(SnapshotDecimal(log.SnapshotJson, "newAmount"));
                break;
            }
            case "card_refund":
            {
                var card = await cardRepo.GetByIdAsync(log.BizId, ct)
                    ?? throw new DomainException($"卡 {log.BizId} 不存在");
                var template = card.Template ?? throw new DomainException("卡模板未配置");
                if (card.Status == CardStatus.Refunded) throw new DomainException("该卡已退卡，无法执行");
                // 审批期间卡可能被继续使用，以终审执行时点重新折算
                var refund = card.CalcRefund(template);
                if (refund <= 0) throw new DomainException("执行时折算退款金额为0，请驳回该申请");
                card.Refund(refund, approverId);
                break;
            }
            case "stock_adjust":
            {
                var partId = SnapshotLong(log.SnapshotJson, "partId");
                var warehouseId = SnapshotLong(log.SnapshotJson, "warehouseId");
                var targetQty = SnapshotDecimal(log.SnapshotJson, "newQty");
                var stock = await stockRepo.GetAsync(warehouseId, partId, ct);
                if (stock is null)
                {
                    if (targetQty == 0) throw new DomainException("无库存记录且目标为0，无需调整");
                    stock = Stock.Create(warehouseId, partId);
                    await stockRepo.AddAsync(stock, ct);
                }
                var delta = targetQty - stock.Qty;
                if (delta == 0) throw new DomainException("当前库存已等于目标数量，无需调整");
                StockTxn txn;
                if (delta > 0)
                {
                    var unitCost = stock.AvgCost; // 盘盈按当前均价入账；无库存时成本记0
                    stock.ApplyInbound(delta, unitCost);
                    txn = StockTxn.Create(StockTxnType.AdjustIn, partId, warehouseId, delta, unitCost,
                        approverId, "stock_adjust", log.Id, null, null, $"审批调整 {log.Summary}");
                }
                else
                {
                    var cost = stock.ApplyOutbound(-delta);
                    txn = StockTxn.Create(StockTxnType.AdjustOut, partId, warehouseId, delta, cost,
                        approverId, "stock_adjust", log.Id, null, null, $"审批调整 {log.Summary}");
                }
                await stockRepo.AddTxnAsync(txn, ct);
                break;
            }
            case "credit":
            case "quotation_price":
                break; // 由业务动作（挂账/发送报价单）消费审批单
            default:
                throw new DomainException($"未知审批业务类型 {log.BizType}");
        }
    }

    private async Task EnsureStepRoleAsync(ApprovalLog log, long approverId, CancellationToken ct)
    {
        var roles = await approvalRepo.GetUserRoleCodesAsync(approverId, ct);
        if (roles.Count == 0) throw new DomainException($"用户 {approverId} 无角色，不能审批");
        var required = log.CurrentRoleCode;
        // 店长可代行任意审批节点（小店一人多岗），其余必须匹配当前节点角色
        if (!roles.Contains(required) && !roles.Contains("manager"))
            throw new DomainException($"当前节点需 {required} 角色审批（用户角色：{string.Join(',', roles)}）");
    }

    private static bool IsStocktakeSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("kind", out var k)
                   && k.ValueKind == JsonValueKind.String && k.GetString() == "stocktake";
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<string> WarehouseLabelAsync(long warehouseId, CancellationToken ct) =>
        $"W{warehouseId}";

    private static decimal SnapshotDecimal(string? json, string prop)
    {
        using var doc = JsonDocument.Parse(json ?? throw new DomainException("审批单缺少快照数据"));
        return doc.RootElement.GetProperty(prop).GetDecimal();
    }

    private static long SnapshotLong(string? json, string prop)
    {
        using var doc = JsonDocument.Parse(json ?? throw new DomainException("审批单缺少快照数据"));
        return doc.RootElement.GetProperty(prop).GetInt64();
    }

    private static ApprovalDto ToDto(ApprovalLog a) => new(
        a.Id, a.BizType, a.BizId, a.BizNo, a.Summary, a.Reason, a.SnapshotJson, a.Amount,
        WorkOrder.Db(a.Status), a.CurrentStep, a.StepCount, a.CurrentRoleCode, a.RequesterId,
        a.ConsumedAt?.ToString("yyyy-MM-dd HH:mm:ss"), a.ChainJson,
        a.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
}
