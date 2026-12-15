using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Insurance;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record SaveInsurerPriceInput(long InsurerId, string CarLevel, string FeeType, decimal PriceValue,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo = null);

public record RegisterClaimInput(long? InsurerId, string? ClaimNo, decimal? LossAssessAmount = null,
    string? LossOverBearer = null, decimal? SalvageAmount = null, string? SalvageNote = null,
    long OperatorId = 1);

public record InsurerAgreementDto(long InsurerId, string CarLevel, decimal? LaborPrice,
    decimal? OriginalDiscount, decimal? BrandDiscount, decimal? ManageFeeCap);

public record ClaimResultDto(long WoId, string WoNo, string Status, decimal? LossAssessAmount,
    decimal? LossVarianceRate, string? LossOverBearer);

public class InsuranceAppService(
    IWorkOrderRepository woRepo, IInsurerPriceRepository priceRepo,
    ICustomerRepository custRepo, ISearchRepository searchRepo, IUnitOfWork uow)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public Task<List<InsurerOptionRow>> ListInsurersAsync(CancellationToken ct = default) =>
        searchRepo.ListInsurersAsync(ct);

    public Task<PagedResult<InsuranceClaimRow>> ListClaimsAsync(string? status, string? keyword,
        int page, int size, CancellationToken ct = default) =>
        searchRepo.ListInsuranceClaimsAsync(status, keyword, page, size, ct);

    public Task<List<InsurerPriceRow>> ListPricesAsync(long? insurerId, CancellationToken ct = default) =>
        searchRepo.ListInsurerPricesAsync(insurerId, ct);

    public async Task<InsurerAgreementDto> GetAgreementAsync(long insurerId, string? carLevel,
        CancellationToken ct = default)
    {
        await EnsureInsurerAsync(insurerId, ct);
        var level = string.IsNullOrWhiteSpace(carLevel) ? "all" : carLevel.Trim().ToLowerInvariant();
        var map = await priceRepo.GetEffectiveMapAsync(insurerId, level, DateOnly.FromDateTime(DateTime.Today), ct);
        decimal? Val(InsurerFeeType fee) => map.TryGetValue(fee, out var v) ? v : null;
        return new InsurerAgreementDto(insurerId, level,
            Val(InsurerFeeType.LaborPrice), Val(InsurerFeeType.OriginalDiscount),
            Val(InsurerFeeType.BrandDiscount), Val(InsurerFeeType.ManageFeeCap));
    }

    public async Task<InsurerPriceItem> CreatePriceAsync(SaveInsurerPriceInput input, CancellationToken ct = default)
    {
        await EnsureInsurerAsync(input.InsurerId, ct);
        var item = InsurerPriceItem.Create(input.InsurerId, NormalizeCarLevel(input.CarLevel),
            ParseFeeType(input.FeeType), input.PriceValue, input.EffectiveFrom, input.EffectiveTo);
        await priceRepo.AddAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        return item;
    }

    public async Task<InsurerPriceItem> UpdatePriceAsync(long id, SaveInsurerPriceInput input,
        CancellationToken ct = default)
    {
        var item = await priceRepo.GetAsync(id, ct) ?? throw new DomainException($"协议价 #{id} 不存在");
        await EnsureInsurerAsync(input.InsurerId, ct);
        item.Update(NormalizeCarLevel(input.CarLevel), ParseFeeType(input.FeeType), input.PriceValue,
            input.EffectiveFrom, input.EffectiveTo);
        await uow.SaveChangesAsync(ct);
        return item;
    }

    public async Task DeletePriceAsync(long id, CancellationToken ct = default)
    {
        await priceRepo.RemoveAsync(id, ct);
        await uow.SaveChangesAsync(ct);
    }

    public async Task<ClaimResultDto> RegisterClaimAsync(long woId, RegisterClaimInput input,
        CancellationToken ct = default)
    {
        var wo = await woRepo.GetWithItemsAsync(woId, ct) ?? throw new DomainException($"工单 {woId} 不存在");
        var insurerId = input.InsurerId ?? wo.InsurerId
            ?? throw new DomainException("理赔工单必须选择保险公司");
        await EnsureInsurerAsync(insurerId, ct);

        string? salvageJson = null;
        if (input.SalvageAmount is decimal salvage)
        {
            if (salvage < 0) throw new DomainException("残值金额不能为负");
            if (salvage > 100m && string.IsNullOrWhiteSpace(input.SalvageNote))
                throw new DomainException("旧件残值超过 100 元必须登记去向说明（车主收回/门店处置）");
            salvageJson = JsonSerializer.Serialize(new { amount = salvage, note = input.SalvageNote }, JsonOpts);
        }

        wo.RegisterClaim(insurerId, input.ClaimNo ?? wo.ClaimNo ?? "",
            input.LossAssessAmount, input.LossOverBearer, salvageJson, input.OperatorId);
        await uow.SaveChangesAsync(ct);
        return new ClaimResultDto(wo.Id, wo.WoNo, WorkOrder.Db(wo.Status), wo.LossAssessAmount,
            wo.LossVarianceRate, wo.LossOverBearer);
    }

    private async Task EnsureInsurerAsync(long insurerId, CancellationToken ct)
    {
        var insurer = await custRepo.GetByIdAsync(insurerId, ct)
            ?? throw new DomainException($"保险公司 #{insurerId} 不存在");
        if (insurer.CustType != CustomerType.Insurer)
            throw new DomainException($"{insurer.Name} 不是保险公司客户，请先在客户档案中维护为保险公司");
    }

    private static string NormalizeCarLevel(string raw)
    {
        var value = string.IsNullOrWhiteSpace(raw) ? "all" : raw.Trim().ToLowerInvariant();
        if (!InsurerPriceItem.CarLevels.Contains(value))
            throw new DomainException($"未知车型级别：{raw}");
        return value;
    }

    private static InsurerFeeType ParseFeeType(string raw)
    {
        var normalized = string.Concat(raw.Split('_')
            .Where(s => s.Length > 0)
            .Select(s => char.ToUpper(s[0]) + s[1..]));
        if (!Enum.TryParse<InsurerFeeType>(normalized, true, out var feeType))
            throw new DomainException($"未知费用类型：{raw}");
        return feeType;
    }
}
