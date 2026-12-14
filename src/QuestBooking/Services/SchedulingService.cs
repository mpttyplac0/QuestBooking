using QuestBooking.Data;
using QuestBooking.Models;

namespace QuestBooking.Services;

public interface ISchedulingService
{
    Task<ServiceResult<GameSession>> CreateSessionAsync(GameSession session);
    Task<ServiceResult<GameSession>> UpdateSessionAsync(GameSession session);
    Task<List<GameSession>> FindRoomConflictsAsync(GameSession session);
    Task<ServiceResult> DeleteSessionAsync(int sessionId);
}

/// <summary>
/// Фічі розкладу:
///  • тривалість гри 30–180 хв і проведення в робочі години 10:00–23:00;
///  • кількість місць не перевищує місткість кімнати;
///  • кімната і ведучий не можуть бути зайняті двома іграми одночасно;
///  • ведучий не проводить більше ігор на день, ніж його денний ліміт.
/// </summary>
public class SchedulingService : ISchedulingService
{
    private readonly ISessionRepository _sessions;
    private readonly IRepository<Room> _rooms;
    private readonly IRepository<GameMaster> _gameMasters;
    private readonly IBookingRepository _bookings;
    private readonly IClock _clock;

    public SchedulingService(ISessionRepository sessions, IRepository<Room> rooms,
        IRepository<GameMaster> gameMasters, IBookingRepository bookings, IClock clock)
    {
        _bookings = bookings;
        _sessions = sessions;
        _rooms = rooms;
        _gameMasters = gameMasters;
        _clock = clock;
    }

    /// <summary>Два проміжки перетинаються, якщо один починається раніше, ніж закінчується інший.
    /// Ігри «впритул» (кінець одного = початок іншого) не вважаються конфліктом.</summary>
    public static bool Overlaps(DateTime start1, DateTime end1, DateTime start2, DateTime end2)
        => start1 < end2 && start2 < end1;

    public Task<ServiceResult<GameSession>> CreateSessionAsync(GameSession session)
        => SaveAsync(session, isNew: true);

    public Task<ServiceResult<GameSession>> UpdateSessionAsync(GameSession session)
        => SaveAsync(session, isNew: false);

    public async Task<List<GameSession>> FindRoomConflictsAsync(GameSession session)
    {
        var sameDay = await _sessions.GetByRoomAndDateAsync(session.RoomId, session.StartTime.Date);
        return sameDay
            .Where(s => s.Id != session.Id && Overlaps(session.StartTime, session.EndTime, s.StartTime, s.EndTime))
            .ToList();
    }

    /// <summary>Видалення дозволене лише для гри без активних бронювань — щоб гравці не втратили оплачені місця.</summary>
    public async Task<ServiceResult> DeleteSessionAsync(int sessionId)
    {
        var session = await _sessions.GetByIdAsync(sessionId);
        if (session == null) return ServiceResult.Fail("Гру не знайдено.");

        var booked = await _bookings.CountActiveForSessionAsync(sessionId);
        if (booked > 0)
            return ServiceResult.Fail(
                $"Неможливо видалити гру «{session.Title}»: на неї заброньовано місць — {booked}. Спершу скасуйте бронювання.");

        await _sessions.DeleteAsync(session);
        return ServiceResult.Ok();
    }

    private async Task<ServiceResult<GameSession>> SaveAsync(GameSession session, bool isNew)
    {
        var error = ValidateTime(session);
        if (error != null) return ServiceResult<GameSession>.Fail(error);

        var room = await _rooms.GetByIdAsync(session.RoomId);
        if (room == null) return ServiceResult<GameSession>.Fail("Обрану кімнату не знайдено.");

        var gameMaster = await _gameMasters.GetByIdAsync(session.GameMasterId);
        if (gameMaster == null) return ServiceResult<GameSession>.Fail("Обраного ведучого не знайдено.");

        if (session.MaxParticipants < 1)
            return ServiceResult<GameSession>.Fail("Кількість місць має бути не менше 1.");

        if (session.MaxParticipants > room.Capacity)
            return ServiceResult<GameSession>.Fail(
                $"Кількість місць ({session.MaxParticipants}) перевищує місткість кімнати «{room.Name}» ({room.Capacity}).");

        if (!isNew)
        {
            var booked = await _bookings.CountActiveForSessionAsync(session.Id);
            if (session.MaxParticipants < booked)
                return ServiceResult<GameSession>.Fail(
                    $"Не можна зменшити кількість місць до {session.MaxParticipants}: на гру вже заброньовано місць — {booked}.");
        }

        var roomConflict = (await FindRoomConflictsAsync(session)).FirstOrDefault();
        if (roomConflict != null)
            return ServiceResult<GameSession>.Fail(
                $"Кімната «{room.Name}» зайнята у цей час: «{roomConflict.Title}» {roomConflict.StartTime:HH:mm}–{roomConflict.EndTime:HH:mm}.");

        var gameMasterDay = (await _sessions.GetByGameMasterAndDateAsync(session.GameMasterId, session.StartTime.Date))
            .Where(s => s.Id != session.Id).ToList();

        var gameMasterConflict = gameMasterDay.FirstOrDefault(s =>
            Overlaps(session.StartTime, session.EndTime, s.StartTime, s.EndTime));
        if (gameMasterConflict != null)
            return ServiceResult<GameSession>.Fail(
                $"Ведучий {gameMaster.FullName} у цей час проводить «{gameMasterConflict.Title}».");

        if (gameMasterDay.Count >= gameMaster.MaxSessionsPerDay)
            return ServiceResult<GameSession>.Fail(
                $"Ведучий {gameMaster.FullName} вже має {gameMasterDay.Count} ігор цього дня (ліміт {gameMaster.MaxSessionsPerDay}).");

        if (isNew) await _sessions.AddAsync(session);
        else await _sessions.UpdateAsync(session);

        return ServiceResult<GameSession>.Ok(session);
    }

    private string? ValidateTime(GameSession s)
    {
        if (s.DurationMinutes < QuestRules.MinDurationMinutes || s.DurationMinutes > QuestRules.MaxDurationMinutes)
            return $"Тривалість гри має бути від {QuestRules.MinDurationMinutes} до {QuestRules.MaxDurationMinutes} хвилин.";

        if (s.StartTime <= _clock.Now)
            return "Не можна запланувати гру на минулий час.";

        var opening = s.StartTime.Date.AddHours(QuestRules.OpeningHour);
        var closing = s.StartTime.Date.AddHours(QuestRules.ClosingHour);
        if (s.StartTime < opening || s.EndTime > closing)
            return $"Гра має проходити в робочі години квест-центру ({QuestRules.OpeningHour:00}:00–{QuestRules.ClosingHour}:00).";

        return null;
    }
}
