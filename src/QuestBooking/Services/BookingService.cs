using System.Globalization;
using QuestBooking.Data;
using QuestBooking.Models;

namespace QuestBooking.Services;

public interface IBookingService
{
    Task<ServiceResult<Booking>> BookAsync(int sessionId, int playerId);
    Task<ServiceResult> CancelAsync(int bookingId);
    Task<int> GetFreePlacesAsync(GameSession session);
}

/// <summary>
/// Фічі бронювання:
///  • бронювання лише на майбутню гру і лише за наявності вільних місць;
///  • заборона повторного бронювання та бронювання гри, що перетинається в часі з іншою грою гравця;
///  • ліміт — не більше 5 активних бронювань на календарний тиждень (пн–нд);
///  • скасування не пізніше ніж за 2 години до початку гри;
///  • розрахунок ціни зі знижками (через IPricingService).
/// </summary>
public class BookingService : IBookingService
{
    private readonly IBookingRepository _bookings;
    private readonly ISessionRepository _sessions;
    private readonly IRepository<Player> _players;
    private readonly IPricingService _pricing;
    private readonly IClock _clock;

    public BookingService(IBookingRepository bookings, ISessionRepository sessions,
        IRepository<Player> players, IPricingService pricing, IClock clock)
    {
        _bookings = bookings;
        _sessions = sessions;
        _players = players;
        _pricing = pricing;
        _clock = clock;
    }

    public async Task<ServiceResult<Booking>> BookAsync(int sessionId, int playerId)
    {
        var session = await _sessions.GetByIdAsync(sessionId);
        if (session == null) return ServiceResult<Booking>.Fail("Гру не знайдено.");

        var player = await _players.GetByIdAsync(playerId);
        if (player == null) return ServiceResult<Booking>.Fail("Гравця не знайдено.");

        var now = _clock.Now;
        if (session.StartTime <= now)
            return ServiceResult<Booking>.Fail("Гра вже розпочалася — бронювання неможливе.");

        var playerBookings = await _bookings.GetActiveByPlayerAsync(playerId);

        if (playerBookings.Any(b => b.SessionId == sessionId))
            return ServiceResult<Booking>.Fail("Цей гравець уже забронював місце на цю гру.");

        var taken = await _bookings.CountActiveForSessionAsync(sessionId);
        if (taken >= session.MaxParticipants)
            return ServiceResult<Booking>.Fail("Вільних місць немає.");

        var overlapping = playerBookings.FirstOrDefault(b => b.Session != null &&
            SchedulingService.Overlaps(session.StartTime, session.EndTime, b.Session.StartTime, b.Session.EndTime));
        if (overlapping != null)
            return ServiceResult<Booking>.Fail(
                $"У гравця вже є гра «{overlapping.Session!.Title}» у цей час.");

        var weekCount = playerBookings.Count(b => b.Session != null && SameWeek(b.Session.StartTime, session.StartTime));
        if (weekCount >= QuestRules.MaxBookingsPerWeek)
            return ServiceResult<Booking>.Fail(
                $"Перевищено ліміт: не більше {QuestRules.MaxBookingsPerWeek} ігор на тиждень.");

        var booking = new Booking
        {
            SessionId = sessionId,
            PlayerId = playerId,
            CreatedAt = now,
            Status = BookingStatus.Active,
            PaidPrice = _pricing.CalculatePrice(session.Price, player.Card, session.StartTime, now)
        };

        await _bookings.AddAsync(booking);
        return ServiceResult<Booking>.Ok(booking);
    }

    public async Task<ServiceResult> CancelAsync(int bookingId)
    {
        var booking = await _bookings.GetByIdAsync(bookingId);
        if (booking == null) return ServiceResult.Fail("Бронювання не знайдено.");

        if (booking.Status == BookingStatus.Cancelled)
            return ServiceResult.Fail("Це бронювання вже скасовано.");

        var session = booking.Session ?? await _sessions.GetByIdAsync(booking.SessionId);
        if (session == null) return ServiceResult.Fail("Гру не знайдено.");

        if (session.StartTime - _clock.Now < TimeSpan.FromHours(QuestRules.MinHoursBeforeCancel))
            return ServiceResult.Fail(
                $"Скасування можливе не пізніше ніж за {QuestRules.MinHoursBeforeCancel} години до початку гри.");

        booking.Status = BookingStatus.Cancelled;
        await _bookings.UpdateAsync(booking);
        return ServiceResult.Ok();
    }

    public async Task<int> GetFreePlacesAsync(GameSession session)
    {
        var taken = await _bookings.CountActiveForSessionAsync(session.Id);
        return Math.Max(0, session.MaxParticipants - taken);
    }

    /// <summary>Чи належать дві дати до одного календарного тижня (ISO 8601, пн–нд).</summary>
    internal static bool SameWeek(DateTime a, DateTime b)
        => ISOWeek.GetYear(a) == ISOWeek.GetYear(b) && ISOWeek.GetWeekOfYear(a) == ISOWeek.GetWeekOfYear(b);
}
