using QuestBooking.Data;
using QuestBooking.Models;
using QuestBooking.Services;
using Moq;

namespace QuestBooking.UnitTests;

/// <summary>
/// Фічі розкладу: F4 тривалість і робочі години, F5 місткість кімнати, F3 конфлікти кімнати й ведучого, F9 безпечне видалення.
/// Усі залежності (репозиторії, годинник) замінені Moq.
/// </summary>
public class SchedulingServiceTests
{
    private static readonly DateTime Now = new(2026, 3, 2, 9, 0, 0);      // понеділок
    private static readonly DateTime Day = new(2026, 3, 4);               // середа

    private readonly Mock<ISessionRepository> _sessions = new();
    private readonly Mock<IRepository<Room>> _rooms = new();
    private readonly Mock<IRepository<GameMaster>> _gameMasters = new();
    private readonly Mock<IClock> _clock = new();
    private readonly Mock<IBookingRepository> _sessionBookings = new();
    private readonly SchedulingService _sut;

    private readonly Room _room = new() { Id = 1, Name = "Шахта 13", Capacity = 6 };
    private readonly GameMaster _gameMaster = new() { Id = 7, FullName = "Ірина Коваль", MaxSessionsPerDay = 2 };

    public SchedulingServiceTests()
    {
        _clock.Setup(c => c.Now).Returns(Now);
        _rooms.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(_room);
        _gameMasters.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(_gameMaster);
        _sessions.Setup(r => r.GetByRoomAndDateAsync(It.IsAny<int>(), It.IsAny<DateTime>())).ReturnsAsync(new List<GameSession>());
        _sessions.Setup(r => r.GetByGameMasterAndDateAsync(It.IsAny<int>(), It.IsAny<DateTime>())).ReturnsAsync(new List<GameSession>());

        _sut = new SchedulingService(_sessions.Object, _rooms.Object, _gameMasters.Object, _sessionBookings.Object, _clock.Object);
    }

    private static GameSession NewSession(int hour = 10, int minute = 0, int duration = 60, int places = 4) => new()
    {
        Title = "Нічна зміна",
        RoomId = 1,
        GameMasterId = 7,
        StartTime = Day.AddHours(hour).AddMinutes(minute),
        DurationMinutes = duration,
        MaxParticipants = places,
        Price = 200
    };

    [Fact]
    public async Task CreateSession_ValidData_SucceedsAndSavesOnce()
    {
        // Arrange
        var session = NewSession();

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Null(result.Error);
        Assert.Same(session, result.Value);
        _sessions.Verify(r => r.AddAsync(session), Times.Once);
    }

    [Theory]
    [InlineData(29)]
    [InlineData(181)]
    public async Task CreateSession_DurationOutOfRange_Fails(int duration)
    {
        // Arrange
        var session = NewSession(duration: duration);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("від 30 до 180 хвилин", result.Error);
        _sessions.Verify(r => r.AddAsync(It.IsAny<GameSession>()), Times.Never);
    }

    [Theory]
    [InlineData(QuestRules.MinDurationMinutes)]
    [InlineData(QuestRules.MaxDurationMinutes)]
    public async Task CreateSession_DurationExactlyOnBoundary_Succeeds(int duration)
    {
        // Arrange — межі 30 та 180 хв допустимі
        var session = NewSession(hour: 12, duration: duration);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task CreateSession_EndsAfterClosing_Fails()
    {
        // Arrange — 22:30 + 60 хв = 23:30, після закриття
        var session = NewSession(hour: 22, minute: 30, duration: 60);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.False(result.Succeeded);
        Assert.StartsWith("Гра має проходити в робочі години", result.Error);
    }

    [Fact]
    public async Task CreateSession_EndsExactlyAtClosing_Succeeds()
    {
        // Arrange — межа: 22:00 + 60 хв = рівно 23:00
        var session = NewSession(hour: 22, duration: 60);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task CreateSession_InThePast_Fails()
    {
        // Arrange
        var session = NewSession();
        session.StartTime = Now.AddHours(-1);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal("Не можна запланувати гру на минулий час.", result.Error);
    }

    [Fact]
    public async Task CreateSession_PlacesExceedRoomCapacity_Fails()
    {
        // Arrange — 7 місць у кімнаті на 6 гравців
        var session = NewSession(places: 7);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("перевищує місткість кімнати", result.Error);
    }

    [Fact]
    public async Task CreateSession_PlacesEqualRoomCapacity_Succeeds()
    {
        // Arrange — межа: рівно 6 місць
        var session = NewSession(places: 6);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.True(result.Succeeded, result.Error);
    }

    [Fact]
    public async Task CreateSession_RoomBusyAtSameTime_FailsAndDoesNotSave()
    {
        // Arrange — у кімнаті вже є гра 10:00–11:00, нова о 10:30
        var existing = new GameSession { Id = 5, Title = "Підземелля", RoomId = 1, StartTime = Day.AddHours(10), DurationMinutes = 60 };
        _sessions.Setup(r => r.GetByRoomAndDateAsync(1, Day)).ReturnsAsync(new List<GameSession> { existing });
        var session = NewSession(hour: 10, minute: 30);

        // Act
        var result = await _sut.CreateSessionAsync(session);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Підземелля", result.Error);
        _sessions.Verify(r => r.AddAsync(It.IsAny<GameSession>()), Times.Never);
    }

    [Fact]
    public async Task FindRoomConflicts_BackToBackSessions_ReturnsEmpty()
    {
        // Arrange — межа: попереднє закінчується о 10:00, нове починається о 10:00
        var existing = new GameSession { Id = 5, Title = "Підземелля", RoomId = 1, StartTime = Day.AddHours(9), DurationMinutes = 60 };
        _sessions.Setup(r => r.GetByRoomAndDateAsync(1, Day)).ReturnsAsync(new List<GameSession> { existing });

        // Act
        var conflicts = await _sut.FindRoomConflictsAsync(NewSession(hour: 10));

        // Assert
        Assert.Empty(conflicts);
    }

    [Fact]
    public async Task FindRoomConflicts_EditingSameSession_IgnoresItself()
    {
        // Arrange — при редагуванні гра не повинна конфліктувати сама з собою
        var existing = new GameSession { Id = 5, Title = "Нічна зміна", RoomId = 1, StartTime = Day.AddHours(10), DurationMinutes = 60 };
        var other = new GameSession { Id = 6, Title = "Привид маяка", RoomId = 1, StartTime = Day.AddHours(10).AddMinutes(30), DurationMinutes = 60 };
        _sessions.Setup(r => r.GetByRoomAndDateAsync(1, Day)).ReturnsAsync(new List<GameSession> { existing, other });
        var edited = NewSession(hour: 10);
        edited.Id = 5;

        // Act
        var conflicts = await _sut.FindRoomConflictsAsync(edited);

        // Assert
        var single = Assert.Single(conflicts);
        Assert.Equal(6, single.Id);
    }

    [Fact]
    public async Task CreateSession_GameMasterBusyInAnotherRoom_Fails()
    {
        // Arrange
        var busy = new GameSession { Id = 9, Title = "Таємниця бібліотеки", RoomId = 2, GameMasterId = 7, StartTime = Day.AddHours(10), DurationMinutes = 90 };
        _sessions.Setup(r => r.GetByGameMasterAndDateAsync(7, Day)).ReturnsAsync(new List<GameSession> { busy });

        // Act
        var result = await _sut.CreateSessionAsync(NewSession(hour: 11));

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Ірина Коваль", result.Error);
        Assert.Contains("Таємниця бібліотеки", result.Error);
    }

    [Fact]
    public async Task CreateSession_GameMasterDailyLimitReached_Fails()
    {
        // Arrange — ліміт ведучого 2, уже є 2 гри цього дня
        _sessions.Setup(r => r.GetByGameMasterAndDateAsync(7, Day)).ReturnsAsync(new List<GameSession>
        {
            new() { Id = 1, Title = "А", StartTime = Day.AddHours(11), DurationMinutes = 60 },
            new() { Id = 2, Title = "Б", StartTime = Day.AddHours(15), DurationMinutes = 60 }
        });

        // Act
        var result = await _sut.CreateSessionAsync(NewSession(hour: 18));

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("ліміт 2", result.Error);
    }

    [Fact]
    public async Task UpdateSession_PlacesBelowActiveBookings_Fails()
    {
        // Arrange — на гру вже заброньовано 3 місця, а кількість місць зменшують до 2
        var session = NewSession(places: 2);
        session.Id = 5;
        _sessionBookings.Setup(r => r.CountActiveForSessionAsync(5)).ReturnsAsync(3);

        // Act
        var result = await _sut.UpdateSessionAsync(session);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("вже заброньовано місць — 3", result.Error);
        _sessions.Verify(r => r.UpdateAsync(It.IsAny<GameSession>()), Times.Never);
    }

    [Fact]
    public async Task UpdateSession_PlacesEqualActiveBookings_Succeeds()
    {
        // Arrange — межа: місць рівно стільки, скільки бронювань
        var session = NewSession(places: 3);
        session.Id = 5;
        _sessionBookings.Setup(r => r.CountActiveForSessionAsync(5)).ReturnsAsync(3);

        // Act
        var result = await _sut.UpdateSessionAsync(session);

        // Assert
        Assert.True(result.Succeeded, result.Error);
        _sessions.Verify(r => r.UpdateAsync(session), Times.Once);
    }

    [Fact]
    public async Task DeleteSession_WithActiveBookings_FailsAndKeepsSession()
    {
        // Arrange
        var session = NewSession();
        session.Id = 5;
        _sessions.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(session);
        _sessionBookings.Setup(r => r.CountActiveForSessionAsync(5)).ReturnsAsync(1);

        // Act
        var result = await _sut.DeleteSessionAsync(5);

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("Спершу скасуйте бронювання", result.Error);
        _sessions.Verify(r => r.DeleteAsync(It.IsAny<GameSession>()), Times.Never);
    }

    [Fact]
    public async Task DeleteSession_WithoutActiveBookings_Deletes()
    {
        // Arrange — межа: 0 активних бронювань
        var session = NewSession();
        session.Id = 5;
        _sessions.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(session);
        _sessionBookings.Setup(r => r.CountActiveForSessionAsync(5)).ReturnsAsync(0);

        // Act
        var result = await _sut.DeleteSessionAsync(5);

        // Assert
        Assert.True(result.Succeeded);
        _sessions.Verify(r => r.DeleteAsync(session), Times.Once);
    }

    [Theory]
    [InlineData(10, 60, 10, 60, true)]   // однаковий час
    [InlineData(10, 60, 10.5, 60, true)] // часткове перекриття
    [InlineData(10, 60, 11, 60, false)]  // впритул — не конфлікт
    [InlineData(10, 120, 10.5, 30, true)] // вкладена гра
    [InlineData(12, 60, 10, 60, false)]  // раніше і не перетинається
    public void Overlaps_VariousIntervals_ReturnsExpected(double h1, int d1, double h2, int d2, bool expected)
    {
        // Arrange
        var s1 = Day.AddHours(h1);
        var s2 = Day.AddHours(h2);

        // Act
        var actual = SchedulingService.Overlaps(s1, s1.AddMinutes(d1), s2, s2.AddMinutes(d2));

        // Assert
        Assert.Equal(expected, actual);
    }
}
