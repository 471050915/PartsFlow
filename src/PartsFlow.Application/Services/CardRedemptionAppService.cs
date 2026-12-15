using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.MemberCards;

namespace PartsFlow.Application.Services;

public record RedeemInput(long OperatorId, long? ServiceItemId = null, decimal? Amount = null,
    decimal Surcharge = 0m, bool ForceConfirm = false, string? BizType = null, long? BizId = null);

public record RedeemResultDto(string CardNo, string CardType, string TxnType,
    decimal? Amount, int? TimesChange, decimal PrincipalBalanceAfter, decimal GiftBalanceAfter);

public class CardRedemptionAppService(IMemberCardRepository cardRepo, IUnitOfWork uow)
{
    public async Task<RedeemResultDto> RedeemAsync(string cardNo, RedeemInput input, CancellationToken ct = default)
    {
        var card = await cardRepo.GetByCardNoAsync(cardNo, ct)
            ?? throw new DomainException($"卡 {cardNo} 不存在");
        var template = card.Template ?? throw new DomainException("卡模板未配置");
        var now = DateTime.Now;

        // 防误核：同卡5分钟内重复核销需二次确认
        if (!input.ForceConfirm && await cardRepo.HasConsumeWithinAsync(card.Id, TimeSpan.FromMinutes(5), ct))
            throw new DomainException("5分钟内已核销过本卡，疑似重复操作；确认无误请携带 forceConfirm=true 重试");

        CardTxn txn;
        if (template.CardType == CardType.Stored)
        {
            if (input.Amount is null or <= 0)
                throw new DomainException("储值卡核销必须传入金额");
            txn = card.RedeemStored(input.Amount.Value, input.OperatorId, now,
                input.ServiceItemId, input.BizType, input.BizId);
        }
        else
        {
            if (input.ServiceItemId is null)
                throw new DomainException("次卡/期限卡/套餐卡核销必须指定服务项目");
            var todayCount = await cardRepo.CountTodayConsumesAsync(card.Id, ct);
            txn = card.RedeemTimes(template, input.ServiceItemId.Value, todayCount,
                input.OperatorId, now, input.Surcharge, input.BizType, input.BizId);
        }

        await uow.SaveChangesAsync(ct);
        return new RedeemResultDto(card.CardNo, PartsFlow.Domain.WorkOrders.WorkOrder.Db(template.CardType),
            PartsFlow.Domain.WorkOrders.WorkOrder.Db(txn.TxnType),
            txn.AmountPrincipal + txn.AmountGift != 0 ? Math.Abs(txn.AmountPrincipal + txn.AmountGift) : null,
            txn.TimesChange != 0 ? txn.TimesChange : null,
            card.PrincipalBalance, card.GiftBalance);
    }
}
