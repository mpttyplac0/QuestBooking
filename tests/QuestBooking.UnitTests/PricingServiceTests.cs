using QuestBooking.Models;
using QuestBooking.Services;

namespace QuestBooking.UnitTests;

/// <summary>Фіча F6 «Знижки»: клубна карта −20 %, раннє бронювання (≥ 7 діб) −10 %, разом не більше 25 %.</summary>
public class PricingServiceTests
{
    private static readonly DateTime Now = new(2026, 3, 2, 9, 0, 0);
    private readonly PricingService _sut = new();

    [Fact]
    public void CalculatePrice_StandardPlayerBookingTomorrow_ReturnsBasePrice()
    {
        // Arrange
        var sessionStart = Now.AddDays(1);

        // Act
        var price = _sut.CalculatePrice(200m, PlayerCard.Standard, sessionStart, Now);

        // Assert
        Assert.Equal(200m, price);
    }

    [Fact]
    public void CalculatePrice_ClubCardPlayer_Applies20PercentDiscount()
    {
        // Arrange
        var sessionStart = Now.AddDays(2);

        // Act
        var price = _sut.CalculatePrice(250m, PlayerCard.ClubCard, sessionStart, Now);

        // Assert
        Assert.Equal(200m, price);
    }

    [Fact]
    public void CalculatePrice_BookedExactly7DaysAhead_AppliesEarlyDiscount()
    {
        // Arrange — межа: рівно 7 діб до початку
        var sessionStart = Now.AddDays(QuestRules.EarlyBookingDays);

        // Act
        var price = _sut.CalculatePrice(220m, PlayerCard.Standard, sessionStart, Now);

        // Assert
        Assert.Equal(198m, price);
    }

    [Fact]
    public void CalculatePrice_BookedOneMinuteLessThan7Days_NoEarlyDiscount()
    {
        // Arrange — на хвилину менше за межу
        var sessionStart = Now.AddDays(QuestRules.EarlyBookingDays).AddMinutes(-1);

        // Act
        var discount = _sut.GetDiscount(PlayerCard.Standard, sessionStart, Now);

        // Assert
        Assert.Equal(0m, discount);
    }

    [Fact]
    public void GetDiscount_ClubCardAndEarly_IsCappedAt25Percent()
    {
        // Arrange — 20 % + 10 % = 30 %, але максимум 25 %
        var sessionStart = Now.AddDays(10);

        // Act
        var discount = _sut.GetDiscount(PlayerCard.ClubCard, sessionStart, Now);
        var price = _sut.CalculatePrice(220m, PlayerCard.ClubCard, sessionStart, Now);

        // Assert
        Assert.Equal(QuestRules.MaxTotalDiscount, discount);
        Assert.InRange(price, 164.99m, 165.01m);
    }

    [Fact]
    public void CalculatePrice_NegativeBasePrice_ThrowsArgumentOutOfRange()
    {
        // Arrange
        var sessionStart = Now.AddDays(1);

        // Act
        Action act = () => _sut.CalculatePrice(-1m, PlayerCard.Standard, sessionStart, Now);

        // Assert
        var ex = Assert.Throws<ArgumentOutOfRangeException>(act);
        Assert.Equal("basePrice", ex.ParamName);
    }
}
