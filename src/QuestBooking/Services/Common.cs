namespace QuestBooking.Services;

/// <summary>Абстракція системного часу — дозволяє підміняти «зараз» у тестах.</summary>
public interface IClock
{
    DateTime Now { get; }
}

public class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}

/// <summary>Бізнес-правила квест-центру в одному місці.</summary>
public static class QuestRules
{
    public const int OpeningHour = 10;         // квест-центр відкривається о 10:00
    public const int ClosingHour = 23;         // і зачиняється о 23:00
    public const int MinDurationMinutes = 30;
    public const int MaxDurationMinutes = 180;
    public const int MinHoursBeforeCancel = 2; // скасування не пізніше ніж за 2 год
    public const int MaxBookingsPerWeek = 5;   // ліміт активних бронювань на тиждень
    public const decimal ClubCardDiscount = 0.20m;
    public const decimal EarlyBookingDiscount = 0.10m;
    public const int EarlyBookingDays = 7;
    public const decimal MaxTotalDiscount = 0.25m;
}

/// <summary>Результат операції бізнес-логіки: успіх або повідомлення про помилку для користувача.</summary>
public class ServiceResult
{
    public bool Succeeded { get; protected init; }
    public string? Error { get; protected init; }

    public static ServiceResult Ok() => new() { Succeeded = true };
    public static ServiceResult Fail(string error) => new() { Succeeded = false, Error = error };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Value { get; private init; }

    public static ServiceResult<T> Ok(T value) => new() { Succeeded = true, Value = value };
    public new static ServiceResult<T> Fail(string error) => new() { Succeeded = false, Error = error };
}
