using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Insurance;

public enum InsurerFeeType { LaborPrice, OriginalDiscount, BrandDiscount, ManageFeeCap }

public class InsurerPriceItem : BaseEntity
{
    public static readonly string[] CarLevels = { "luxury", "mid", "economy", "all" };

    public long InsurerId { get; private set; }
    public string CarLevel { get; private set; } = "all";
    public InsurerFeeType FeeType { get; private set; }
    public decimal PriceValue { get; private set; }
    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly? EffectiveTo { get; private set; }

    private InsurerPriceItem() { }

    public static InsurerPriceItem Create(long insurerId, string carLevel, InsurerFeeType feeType,
        decimal priceValue, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        var item = new InsurerPriceItem();
        item.Apply(insurerId, carLevel, feeType, priceValue, effectiveFrom, effectiveTo);
        return item;
    }

    public void Update(string carLevel, InsurerFeeType feeType, decimal priceValue,
        DateOnly effectiveFrom, DateOnly? effectiveTo) =>
        Apply(InsurerId, carLevel, feeType, priceValue, effectiveFrom, effectiveTo);

    private void Apply(long insurerId, string carLevel, InsurerFeeType feeType, decimal priceValue,
        DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (insurerId <= 0) throw new DomainException("必须选择保险公司");
        if (!CarLevels.Contains(carLevel)) throw new DomainException($"未知车型级别：{carLevel}");
        if (feeType is InsurerFeeType.OriginalDiscount or InsurerFeeType.BrandDiscount or InsurerFeeType.ManageFeeCap
            && priceValue is <= 0 or > 100)
            throw new DomainException("折扣率/费率上限必须在 (0,100] 之间");
        if (feeType == InsurerFeeType.LaborPrice && priceValue <= 0)
            throw new DomainException("工时单价必须大于 0");
        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            throw new DomainException("协议截止日期不能早于起始日期");

        InsurerId = insurerId;
        CarLevel = carLevel;
        FeeType = feeType;
        PriceValue = priceValue;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }
}
