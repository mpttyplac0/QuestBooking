using QuestBooking.Models;

namespace QuestBooking.Services;

public interface IPricingService
{
    /// <summary>Рахує ціну бронювання з урахуванням знижок.</summary>
    decimal CalculatePrice(decimal basePrice, PlayerCard card, DateTime sessionStart, DateTime bookingTime);

    /// <summary>Сумарна знижка (0..MaxTotalDiscount).</summary>
    decimal GetDiscount(PlayerCard card, DateTime sessionStart, DateTime bookingTime);
}

/// <summary>
/// Фіча «Знижки»: клубна карта −20 %, раннє бронювання (не менше ніж за 7 діб) −10 %,
/// знижки сумуються, але загальна знижка не перевищує 25 %.
/// </summary>
public class PricingService : IPricingService
{
    public decimal GetDiscount(PlayerCard card, DateTime sessionStart, DateTime bookingTime)
    {
        decimal discount = 0m;

        if (card == PlayerCard.ClubCard)
            discount += QuestRules.ClubCardDiscount;

        if (sessionStart - bookingTime >= TimeSpan.FromDays(QuestRules.EarlyBookingDays))
            discount += QuestRules.EarlyBookingDiscount;

        return Math.Min(discount, QuestRules.MaxTotalDiscount);
    }

    public decimal CalculatePrice(decimal basePrice, PlayerCard card, DateTime sessionStart, DateTime bookingTime)
    {
        if (basePrice < 0)
            throw new ArgumentOutOfRangeException(nameof(basePrice), "Ціна не може бути від'ємною.");

        var discount = GetDiscount(card, sessionStart, bookingTime);
        return Math.Round(basePrice * (1 - discount), 2, MidpointRounding.AwayFromZero);
    }
}
