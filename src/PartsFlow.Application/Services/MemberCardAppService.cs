using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.MemberCards;
using PartsFlow.Domain.Settlements;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record SaveCardTemplateItemInput(long ServiceItemId, int? Times = null,
    decimal TimesCost = 1m, string? MaterialSpec = null);

public record SaveCardTemplateInput(string TemplateCode, string Name, string CardType, decimal SalePrice,
    int ValidMonths = 12, int? TotalTimes = null, int DailyLimit = 1, decimal GiftAmount = 0m,
    decimal DiscountRate = 100m, string? RefundRule = null, bool Transferable = false,
    bool MultiVehicle = false, int MaxVehicles = 3, int ExpireRemindDays = 30, int GraceDays = 30,
    decimal ExtendFee = 0m, int ExtendLimit = 1, bool CrossStore = false, decimal SalesCommission = 0m,
    bool Status = true, List<SaveCardTemplateItemInput>? Items = null);

public record SellCardInput(long TemplateId, long CustomerId, long? VehicleId = null, long OperatorId = 0);

public record RechargeCardInput(decimal Amount, decimal Gift = 0m, long OperatorId = 0);

public record CardSellResultDto(long CardId, string CardNo, string Status, decimal PrincipalBalance,
    decimal GiftBalance, int? RemainTimes, long? SettleId, string? SettleNo, decimal Amount);

public record CardTxnDto(long Id, string TxnType, decimal AmountPrincipal, decimal AmountGift,
    int TimesChange, long? ServiceItemId, string? ServiceItemName, string? BizType, long? BizId,
    decimal RevenueConfirmed, long? OperatorId, string? OperatorName, DateTime CreatedAt);

public record CardPackageItemDto(long ServiceItemId, string ServiceItemName, int TotalTimes, int RemainTimes);

public record CardDetailDto(long Id, string CardNo, string Status, string CardType, long TemplateId,
    string TemplateName, long CustomerId, string CustomerName, string CustomerPhone, long? VehicleId,
    string? PlateNo, string? SoldSettleNo, DateTime? SoldAt, DateOnly? EffectiveAt, DateOnly? ExpireAt,
    int ExtendedTimes, decimal PrincipalBalance, decimal GiftBalance, int? RemainTimes,
    List<CardPackageItemDto> PackageItems, List<CardTxnDto> Txns);

public class MemberCardAppService(
    IMemberCardRepository cardRepo, ICardTemplateRepository templateRepo,
    ICustomerRepository custRepo, IVehicleRepository vehRepo,
    ISettlementRepository settleRepo, IMasterDataRepository masterRepo,
    ISearchRepository searchRepo, IUnitOfWork uow)
{
    // ===== 卡模板 =====

    public Task<List<CardTemplateRow>> ListTemplatesAsync(bool includeInactive, CancellationToken ct = default) =>
        searchRepo.ListCardTemplatesAsync(includeInactive, ct);

    public async Task<CardTemplate> CreateTemplateAsync(SaveCardTemplateInput input,
        CancellationToken ct = default)
    {
        var type = ParseCardType(input.CardType);
        ValidateTemplate(input, type);
        var code = input.TemplateCode.Trim().ToUpperInvariant();
        if (await templateRepo.ExistsCodeAsync(code, null, ct))
            throw new DomainException($"卡模板编码 {code} 已存在");

        var template = new CardTemplate
        {
            TemplateCode = code,
            Name = input.Name.Trim(),
            CardType = type,
        };
        ApplyTemplate(template, input);
        await templateRepo.AddAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        return template;
    }

    public async Task<CardTemplate> UpdateTemplateAsync(long id, SaveCardTemplateInput input,
        CancellationToken ct = default)
    {
        var type = ParseCardType(input.CardType);
        ValidateTemplate(input, type);
        var template = await templateRepo.GetWithItemsAsync(id, ct)
            ?? throw new DomainException($"卡模板 {id} 不存在");
        var code = input.TemplateCode.Trim().ToUpperInvariant();
        if (await templateRepo.ExistsCodeAsync(code, id, ct))
            throw new DomainException($"卡模板编码 {code} 已存在");

        template.TemplateCode = code;
        template.Name = input.Name.Trim();
        template.CardType = type;
        ApplyTemplate(template, input);
        await uow.SaveChangesAsync(ct);
        return template;
    }

    private static void ApplyTemplate(CardTemplate template, SaveCardTemplateInput input)
    {
        template.SalePrice = input.SalePrice;
        template.ValidMonths = input.ValidMonths;
        template.TotalTimes = template.CardType is CardType.Times or CardType.Period ? input.TotalTimes : null;
        template.DailyLimit = input.DailyLimit;
        template.GiftAmount = template.CardType == CardType.Stored ? input.GiftAmount : 0m;
        template.DiscountRate = input.DiscountRate;
        template.RefundRule = string.IsNullOrWhiteSpace(input.RefundRule) ? "list_price" : input.RefundRule;
        template.Transferable = input.Transferable;
        template.MultiVehicle = input.MultiVehicle;
        template.MaxVehicles = input.MaxVehicles;
        template.ExpireRemindDays = input.ExpireRemindDays;
        template.GraceDays = input.GraceDays;
        template.ExtendFee = input.ExtendFee;
        template.ExtendLimit = input.ExtendLimit;
        template.CrossStore = input.CrossStore;
        template.SalesCommission = input.SalesCommission;
        template.Status = input.Status;

        var items = (input.Items ?? new List<SaveCardTemplateItemInput>())
            .Select(i => (i.ServiceItemId, i.Times, i.TimesCost, i.MaterialSpec))
            .ToList();
        template.ReplaceItems(items);
    }

    private static CardType ParseCardType(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) throw new DomainException("卡类型必填");
        var normalized = QuotationAppService.Normalize(raw.Trim().ToLowerInvariant());
        if (!Enum.TryParse(normalized, true, out CardType type))
            throw new DomainException($"未知卡类型：{raw}");
        return type;
    }

    private static void ValidateTemplate(SaveCardTemplateInput input, CardType type)
    {
        if (string.IsNullOrWhiteSpace(input.TemplateCode)) throw new DomainException("模板编码必填");
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("模板名称必填");
        if (input.SalePrice < 0) throw new DomainException("售卡价格不能为负");
        if (input.ValidMonths < 0) throw new DomainException("有效期月数不能为负");
        if (input.DailyLimit < 1) throw new DomainException("每日核销上限至少为1");
        if (input.GiftAmount < 0) throw new DomainException("赠送金额不能为负");
        if (input.DiscountRate is <= 0 or > 100) throw new DomainException("折扣率必须在(0,100]之间");
        if (type is CardType.Times or CardType.Period && input.TotalTimes is null or <= 0)
            throw new DomainException("次卡/期限卡必须配置总次数");
        if (type == CardType.Package)
        {
            var items = input.Items ?? new List<SaveCardTemplateItemInput>();
            if (items.Count == 0) throw new DomainException("套餐卡必须配置项目明细");
            if (items.Any(i => i.Times is null or <= 0))
                throw new DomainException("套餐卡每个项目必须配置可用次数");
        }
        if (input.Items is { Count: > 0 })
        {
            if (input.Items.Any(i => i.TimesCost <= 0)) throw new DomainException("扣次倍率必须大于0");
            if (input.Items.Select(i => i.ServiceItemId).Distinct().Count() != input.Items.Count)
                throw new DomainException("服务项目不能重复配置");
        }
    }

    // ===== 售卡 / 充值 =====

    public async Task<CardSellResultDto> SellAsync(SellCardInput input, CancellationToken ct = default)
    {
        var template = await templateRepo.GetWithItemsAsync(input.TemplateId, ct)
            ?? throw new DomainException($"卡模板 {input.TemplateId} 不存在");
        if (!template.Status) throw new DomainException("卡模板已下架");
        var customer = await custRepo.GetByIdAsync(input.CustomerId, ct)
            ?? throw new DomainException($"客户 {input.CustomerId} 不存在");
        if (input.VehicleId is long vehicleId)
        {
            var vehicle = await vehRepo.GetByIdAsync(vehicleId, ct)
                ?? throw new DomainException($"车辆 {vehicleId} 不存在");
            if (vehicle.CustomerId != customer.Id)
                throw new DomainException("绑定车辆不属于该客户");
        }

        var now = DateTime.Now;
        var card = MemberCard.Sell(await cardRepo.NextCardNoAsync(ct), template,
            customer.Id, input.VehicleId, input.OperatorId, null, now);
        await cardRepo.AddAsync(card, ct);
        await uow.SaveChangesAsync(ct);

        long? settleId = null;
        string? settleNo = null;
        if (template.SalePrice > 0)
        {
            settleNo = await settleRepo.NextSettleNoAsync(ct);
            var settlement = Settlement.Create(settleNo, "card_sale", card.Id, customer.Id, template.SalePrice);
            await settleRepo.AddAsync(settlement, ct);
            await uow.SaveChangesAsync(ct);
            settleId = settlement.Id;
            card.AttachSaleSettlement(settleNo);
            await uow.SaveChangesAsync(ct);
        }

        return new CardSellResultDto(card.Id, card.CardNo, WorkOrder.Db(card.Status),
            card.PrincipalBalance, card.GiftBalance,
            template.TotalTimes, settleId, settleNo, template.SalePrice);
    }

    public async Task<CardSellResultDto> RechargeAsync(string cardNo, RechargeCardInput input,
        CancellationToken ct = default)
    {
        var card = await cardRepo.GetByCardNoAsync(cardNo, ct)
            ?? throw new DomainException($"卡 {cardNo} 不存在");
        var template = card.Template ?? throw new DomainException("卡模板未配置");
        var txn = card.Recharge(input.Amount, input.Gift, input.OperatorId, DateTime.Now);
        await uow.SaveChangesAsync(ct);

        var settleNo = await settleRepo.NextSettleNoAsync(ct);
        var settlement = Settlement.Create(settleNo, "card_recharge", txn.Id, card.CustomerId, input.Amount);
        await settleRepo.AddAsync(settlement, ct);
        await uow.SaveChangesAsync(ct);

        return new CardSellResultDto(card.Id, card.CardNo, WorkOrder.Db(card.Status),
            card.PrincipalBalance, card.GiftBalance, template.TotalTimes,
            settlement.Id, settleNo, input.Amount);
    }

    // ===== 查询 =====

    public Task<PagedResult<CardListRow>> ListAsync(string? status, string? keyword, int page, int size,
        CancellationToken ct = default) => searchRepo.ListCardsAsync(status, keyword, page, size, ct);

    public async Task<CardDetailDto?> GetAsync(string cardNo, long? operatorId, CancellationToken ct = default)
    {
        var card = await cardRepo.GetByCardNoAsync(cardNo, ct);
        if (card is null) return null;
        var template = card.Template ?? throw new DomainException("卡模板未配置");
        var customer = await custRepo.GetByIdAsync(card.CustomerId, ct);
        var vehicle = card.VehicleId is long vid ? await vehRepo.GetByIdAsync(vid, ct) : null;

        var serviceNames = (await masterRepo.ListServiceItemsAsync(ct))
            .ToDictionary(s => s.Id, s => s.Name);
        var operatorNames = (await searchRepo.ListUsersAsync(null, ct))
            .GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First().RealName);

        var packageItems = template.Items.Select(ti =>
        {
            var used = card.Txns.Where(t => t.ServiceItemId == ti.ServiceItemId && t.TimesChange < 0)
                .Sum(t => t.TimesChange);
            return new CardPackageItemDto(ti.ServiceItemId,
                serviceNames.GetValueOrDefault(ti.ServiceItemId, $"#{ti.ServiceItemId}"),
                ti.Times ?? 0, (ti.Times ?? 0) + used);
        }).ToList();

        var txns = card.Txns.OrderByDescending(t => t.Id).Select(t => new CardTxnDto(
            t.Id, WorkOrder.Db(t.TxnType), t.AmountPrincipal, t.AmountGift, t.TimesChange,
            t.ServiceItemId,
            t.ServiceItemId is long sid ? serviceNames.GetValueOrDefault(sid) : null,
            t.BizType, t.BizId, t.RevenueConfirmed, t.OperatorId,
            t.OperatorId is long oid ? operatorNames.GetValueOrDefault(oid) : null,
            t.CreatedAt)).ToList();

        return new CardDetailDto(card.Id, card.CardNo, WorkOrder.Db(card.Status),
            WorkOrder.Db(template.CardType), template.Id, template.Name,
            card.CustomerId, customer?.Name ?? $"#{card.CustomerId}", customer?.Phone ?? "",
            card.VehicleId, vehicle?.PlateNo, card.SoldSettleNo, card.SoldAt, card.EffectiveAt,
            card.ExpireAt, card.ExtendedTimes, card.PrincipalBalance, card.GiftBalance,
            template.CardType is CardType.Times or CardType.Period ? card.RemainTimes(template) : null,
            packageItems, txns);
    }
}
