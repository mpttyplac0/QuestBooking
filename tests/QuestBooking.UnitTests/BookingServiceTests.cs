using QuestBooking.Data;
using QuestBooking.Models;
using QuestBooking.Services;
using Moq;

namespace QuestBooking.UnitTests;

/// <summary>
/// Фічі бронювання: F1 вільні місця, F2 заборона дублю та перетину в часі, F7 тижневий ліміт,
/// F8 правило скасування за 2 години. Залежності замінені Moq.
/// </summary>
public class BookingServiceTests
{
    private static readonly DateTime Now = new(2026, 3, 2, 9, 0, 0); // понеділок, 09:00

    private readonly Mock<IBookingRepository> _bookings = new();
    private readonly Mock<ISessionRepository> _sessions = new();
    private readonly Mock<IRepository<Player>> _players = new();
    private readonly Mock<IPricingService> _pricing = new();
    private readonly Mock<IClock> _clock = new();
    private readonly BookingService _sut;

    private readonly Player _player = new() { Id = 3, FullName = "Андрій Шевченко", Card = PlayerCard.Standard };
    private readonly GameSession _session;

    public BookingServiceTests()
    {
        _session = new GameSession
        {
            Id = 10, Title = "Нічна зміна", StartTime = new DateTime(2026, 3, 4, 18, 0, 0),
            DurationMinutes = 60, MaxParticipants = 2, Price = 250
        };

        _clock.Setup(c => c.Now).Returns(Now);
        _sessions.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(_session);
        _players.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(_player);
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3)).ReturnsAsync(new List<Booking>());
        _bookings.Setup(r => r.CountActiveForSessionAsync(10)).ReturnsAsync(0);
        _pricing.Setup(p => p.CalculatePrice(It.IsAny<decimal>(), It.IsAny<PlayerCard>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Returns(250m);

        _sut = new BookingService(_bookings.Object, _sessions.Object, _players.Object, _pricing.Object, _clock.Object);
    }

    private static Booking ActiveBookingOn(int sessionId, DateTime start, int duration = 60, string title = "Інше") => new()
    {
        Id = sessionId * 100,
        SessionId = sessionId,
        Status = BookingStatus.Active,
        Session = new GameSession { Id = sessionId, Title = title, StartTime = start, DurationMinutes = duration }
    };

    // ---------- Бронювання ----------

    [Fact]
    public async Task Book_FreePlacesAvailable_CreatesActiveBookingWithCalculatedPrice()
    {
        // Arrange
        _pricing.Setup(p => p.CalculatePrice(250m, PlayerCard.Standard, _session.StartTime, Now)).Returns(225m);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.True(result.Succeeded);
        var booking = Assert.IsType<Booking>(result.Value);
        Assert.Equal(BookingStatus.Active, booking.Status);
        Assert.Equal(225m, booking.PaidPrice);
        Assert.Equal(Now, booking.CreatedAt);
        _bookings.Verify(r => r.AddAsync(It.Is<Booking>(b => b.SessionId == 10 && b.PlayerId == 3)), Times.Once);
    }

    [Fact]
    public async Task Book_SessionIsFull_FailsWithNoPlacesMessage()
    {
        // Arrange — 2 з 2 місць зайняті
        _bookings.Setup(r => r.CountActiveForSessionAsync(10)).ReturnsAsync(2);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal("Вільних місць немає.", result.Error);
        _bookings.Verify(r => r.AddAsync(It.IsAny<Booking>()), Times.Never);
    }

    [Fact]
    public async Task Book_LastFreePlace_Succeeds()
    {
        // Arrange — межа: зайнято 1 з 2, лишилось рівно одне місце
        _bookings.Setup(r => r.CountActiveForSessionAsync(10)).ReturnsAsync(1);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task Book_SessionNotFound_FailsWithoutValue()
    {
        // Arrange
        _sessions.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((GameSession?)null);

        // Act
        var result = await _sut.BookAsync(99, 3);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task Book_SessionAlreadyStarted_Fails()
    {
        // Arrange
        _session.StartTime = Now.AddMinutes(-5);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("вже розпочалася", result.Error);
    }

    [Fact]
    public async Task Book_PlayerAlreadyBookedThisSession_Fails()
    {
        // Arrange
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3))
                 .ReturnsAsync(new List<Booking> { ActiveBookingOn(10, _session.StartTime, title: "Нічна зміна") });

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("уже забронював", result.Error);
    }

    [Fact]
    public async Task Book_OverlapsWithAnotherBookingOfPlayer_Fails()
    {
        // Arrange — у гравця вже є «Привид маяка» 17:30–18:30, а «Нічна зміна» починається о 18:00
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3))
                 .ReturnsAsync(new List<Booking> { ActiveBookingOn(20, _session.StartTime.AddMinutes(-30), title: "Привид маяка") });

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Привид маяка", result.Error);
    }

    [Fact]
    public async Task Book_OtherBookingStartsRightAfter_Succeeds()
    {
        // Arrange — межа: «Нічна зміна» 18:00–19:00, інша гра гравця починається рівно о 19:00
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3))
                 .ReturnsAsync(new List<Booking> { ActiveBookingOn(20, _session.EndTime, title: "Привид маяка") });

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.True(result.Succeeded, result.Error);
        _bookings.Verify(r => r.AddAsync(It.IsAny<Booking>()), Times.Once);
    }

    [Fact]
    public async Task Book_FiveBookingsThisWeek_FailsWeeklyLimit()
    {
        // Arrange — 5 активних бронювань у тому ж тижні (пн 02.03 – нд 08.03)
        var week = Enumerable.Range(0, QuestRules.MaxBookingsPerWeek)
            .Select(i => ActiveBookingOn(30 + i, new DateTime(2026, 3, 5 + (i % 3), 8 + i, 0, 0)))
            .ToList();
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3)).ReturnsAsync(week);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("не більше 5 ігор на тиждень", result.Error);
    }

    [Fact]
    public async Task Book_FourBookingsThisWeek_FifthIsAllowed()
    {
        // Arrange — межа: 4 бронювання, п'яте ще дозволене
        var week = Enumerable.Range(0, QuestRules.MaxBookingsPerWeek - 1)
            .Select(i => ActiveBookingOn(30 + i, new DateTime(2026, 3, 5, 8 + i * 2, 0, 0)))
            .ToList();
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3)).ReturnsAsync(week);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task Book_FiveBookingsInNextWeek_DoNotCountTowardsThisWeek()
    {
        // Arrange — 5 бронювань на наступному тижні (09.03–15.03) не впливають на бронювання в поточному
        var nextWeek = Enumerable.Range(0, 5)
            .Select(i => ActiveBookingOn(40 + i, new DateTime(2026, 3, 9 + i, 10, 0, 0)))
            .ToList();
        _bookings.Setup(r => r.GetActiveByPlayerAsync(3)).ReturnsAsync(nextWeek);

        // Act
        var result = await _sut.BookAsync(10, 3);

        // Assert
        Assert.True(result.Succeeded, result.Error);
        _pricing.Verify(p => p.CalculatePrice(250m, PlayerCard.Standard, _session.StartTime, Now), Times.Once);
    }

    // ---------- Скасування ----------

    private Booking BookingForSessionStartingIn(TimeSpan untilStart, BookingStatus status = BookingStatus.Active)
    {
        _session.StartTime = Now + untilStart;
        var booking = new Booking { Id = 50, SessionId = 10, PlayerId = 3, Session = _session, Status = status };
        _bookings.Setup(r => r.GetByIdAsync(50)).ReturnsAsync(booking);
        return booking;
    }

    [Fact]
    public async Task Cancel_ThreeHoursBeforeStart_SetsCancelledAndSaves()
    {
        // Arrange
        var booking = BookingForSessionStartingIn(TimeSpan.FromHours(3));

        // Act
        var result = await _sut.CancelAsync(50);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        _bookings.Verify(r => r.UpdateAsync(booking), Times.Once);
    }

    [Fact]
    public async Task Cancel_ExactlyTwoHoursBeforeStart_IsAllowed()
    {
        // Arrange — межа: рівно 2 години
        BookingForSessionStartingIn(TimeSpan.FromHours(QuestRules.MinHoursBeforeCancel));

        // Act
        var result = await _sut.CancelAsync(50);

        // Assert
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task Cancel_LessThanTwoHoursBeforeStart_FailsAndKeepsActive()
    {
        // Arrange — 1 год 59 хв до початку
        var booking = BookingForSessionStartingIn(TimeSpan.FromMinutes(119));

        // Act
        var result = await _sut.CancelAsync(50);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("за 2 години", result.Error);
        Assert.Equal(BookingStatus.Active, booking.Status);
        _bookings.Verify(r => r.UpdateAsync(It.IsAny<Booking>()), Times.Never);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelled_Fails()
    {
        // Arrange
        BookingForSessionStartingIn(TimeSpan.FromDays(1), BookingStatus.Cancelled);

        // Act
        var result = await _sut.CancelAsync(50);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal("Це бронювання вже скасовано.", result.Error);
    }

    [Fact]
    public async Task Cancel_BookingNotFound_Fails()
    {
        // Arrange
        _bookings.Setup(r => r.GetByIdAsync(404)).ReturnsAsync((Booking?)null);

        // Act
        var result = await _sut.CancelAsync(404);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal("Бронювання не знайдено.", result.Error);
    }

    // ---------- Вільні місця ----------

    [Fact]
    public async Task GetFreePlaces_SomePlacesTaken_ReturnsRemainder()
    {
        // Arrange
        _session.MaxParticipants = 12;
        _bookings.Setup(r => r.CountActiveForSessionAsync(10)).ReturnsAsync(5);

        // Act
        var free = await _sut.GetFreePlacesAsync(_session);

        // Assert
        Assert.Equal(7, free);
    }

    [Fact]
    public async Task GetFreePlaces_OverbookedAfterCapacityReduced_NeverNegative()
    {
        // Arrange — місця зменшили до 2, а бронювань уже 3
        _bookings.Setup(r => r.CountActiveForSessionAsync(10)).ReturnsAsync(3);

        // Act
        var free = await _sut.GetFreePlacesAsync(_session);

        // Assert
        Assert.True(free >= 0);
        Assert.Equal(0, free);
    }
}
