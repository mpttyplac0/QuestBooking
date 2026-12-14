using OpenQA.Selenium;

namespace QuestBooking.UITests;

/// <summary>Базові UI-сценарії: одна сторінка / одна форма, позитивні й негативні перевірки.</summary>
public class BasicScenarioTests : UiTestBase
{
    [Fact]
    public void HomePage_Opens_ShowsUpcomingSessionsWithFreePlaces()
    {
        // Arrange
        Open("/", By.Id("upcoming-table"));

        // Act
        var rows = Driver.FindElements(By.CssSelector("#upcoming-table tr.session-row"));
        var nightShift = RowContaining("upcoming-table", "Нічна зміна");

        // Assert
        Assert.Equal("Найближчі ігри", Driver.FindElement(By.Id("page-title")).Text);
        Assert.True(rows.Count >= 3, $"Очікувалось щонайменше 3 ігри, знайдено {rows.Count}");
        Assert.Contains("вільно 1 з 2", nightShift.Text);
        Assert.Contains("QuestHub", Driver.Title);
    }

    [Fact]
    public void CreateRoom_ValidData_AppearsInRoomsList()
    {
        // Arrange
        Open("/Rooms", By.Id("rooms-table"));
        Click(By.Id("btn-create"));
        WaitVisible(By.Id("room-form"));

        // Act
        Type(By.Id("Name"), "Підводний човен");
        Type(By.Id("Capacity"), "6");
        Type(By.Id("Description"), "Затоплений відсік і перископ");
        Click(By.Id("btn-save"));

        // Assert
        WaitTextIn(By.Id("flash-success"), "Кімнату «Підводний човен» збережено.");
        var row = RowContaining("rooms-table", "Підводний човен");
        Assert.Equal("6", row.FindElement(By.CssSelector(".col-capacity")).Text);
        Assert.EndsWith("/Rooms", Driver.Url);
    }

    [Fact]
    public void CreateRoom_CapacityAboveLimit_ShowsErrorAndDoesNotSave()
    {
        // Arrange
        Open("/Rooms/Create", By.Id("room-form"));

        // Act — межа 8, вводимо 9
        Type(By.Id("Name"), "Велика кімната");
        Type(By.Id("Capacity"), "9");
        Click(By.Id("btn-save"));

        // Assert
        var error = WaitVisible(By.CssSelector("span[data-valmsg-for='Capacity']"));
        Assert.Equal("Місткість кімнати має бути від 2 до 8 гравців.", error.Text);
        Assert.Contains("input-validation-error", Driver.FindElement(By.Id("Capacity")).GetDomAttribute("class"));

        Open("/Rooms", By.Id("rooms-table"));
        Assert.DoesNotContain(Rows("rooms-table"), r => r.Text.Contains("Велика кімната"));
    }

    [Fact]
    public void CreatePlayer_InvalidEmailAndPhone_ShowsFieldErrors()
    {
        // Arrange
        Open("/Players/Create", By.Id("player-form"));

        // Act
        Type(By.Id("FullName"), "Петро Іваненко");
        Type(By.Id("Email"), "petro-at-mail");
        Type(By.Id("Phone"), "0501234567");
        Click(By.Id("btn-save"));

        // Assert
        var emailError = WaitVisible(By.CssSelector("span[data-valmsg-for='Email']"));
        var phoneError = WaitVisible(By.CssSelector("span[data-valmsg-for='Phone']"));
        Assert.Equal("Некоректний формат email.", emailError.Text);
        Assert.Equal("Телефон у форматі +380XXXXXXXXX.", phoneError.Text);
        Assert.Equal("Новий гравець", Driver.FindElement(By.Id("page-title")).Text);
    }

    [Fact]
    public void CreateSession_DurationTooShort_ShowsBusinessRuleError()
    {
        // Arrange
        Open("/Sessions/Create", By.Id("session-form"));

        // Act — 20 хв менше за мінімум 30
        FillSessionForm("Експрес-квест", "Шахта 13", "Олег Мельник",
            DateTimeLocal(3, 12), duration: 20, places: 4, price: 150);

        // Assert
        var summary = WaitVisible(By.Id("form-errors"));
        Assert.Contains("Тривалість гри має бути від 30 до 180 хвилин.", summary.Text);
        Assert.Contains("/Sessions/Save", Driver.Url);
        Assert.Equal("Експрес-квест", Driver.FindElement(By.Id("Title")).GetDomProperty("value"));
    }

    [Fact]
    public void SessionsFilter_BySelectedRoom_ShowsOnlyThatRoom()
    {
        // Arrange
        Open("/Sessions", By.Id("sessions-table"));
        var totalBefore = Driver.FindElements(By.CssSelector("#sessions-table tr.session-row")).Count;

        // Act
        Select(By.Id("filter-room"), "Бейкер-стріт, 221Б");
        Click(By.Id("btn-filter"));
        WaitUrlContains("roomId=");

        // Assert
        var rooms = Driver.FindElements(By.CssSelector("#sessions-table tr.session-row .col-room"))
            .Select(e => e.Text).ToList();
        Assert.NotEmpty(rooms);
        Assert.All(rooms, h => Assert.Equal("Бейкер-стріт, 221Б", h));
        Assert.True(rooms.Count < totalBefore);
    }

    [Fact]
    public void DeleteSession_WithActiveBookings_ShowsErrorAndKeepsBookings()
    {
        // Arrange — на «Нічну зміну» місце забронював Тарас Гнатюк
        Open("/Sessions", By.Id("sessions-table"));
        var row = RowContaining("sessions-table", "Нічна зміна");

        // Act
        row.FindElement(By.CssSelector("button.btn-danger")).Click();

        // Assert — видалення заборонене, гра й бронювання гравця збереглися
        var error = WaitVisible(By.Id("flash-error"));
        Assert.Equal("Неможливо видалити гру «Нічна зміна»: на неї заброньовано місць — 1. Спершу скасуйте бронювання.", error.Text);
        Assert.Contains(Rows("sessions-table"), r => r.Text.Contains("Нічна зміна"));

        Open("/Bookings", By.Id("bookings-table"));
        Assert.Contains("Активний", RowContaining("bookings-table", "Нічна зміна").Text);
    }

    [Fact]
    public void DeleteRoom_WithScheduledSessions_ShowsErrorAndKeepsRoom()
    {
        // Arrange
        Open("/Rooms", By.Id("rooms-table"));
        var row = RowContaining("rooms-table", "Орбітальна станція");

        // Act
        row.FindElement(By.CssSelector("button.btn-danger")).Click();

        // Assert
        var error = WaitVisible(By.Id("flash-error"));
        Assert.Equal("Неможливо видалити кімнату «Орбітальна станція»: у ній заплановані ігри.", error.Text);
        Assert.Contains(Rows("rooms-table"), r => r.Text.Contains("Орбітальна станція"));
    }
}
