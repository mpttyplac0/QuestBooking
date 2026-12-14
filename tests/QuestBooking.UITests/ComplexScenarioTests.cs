using OpenQA.Selenium;

namespace QuestBooking.UITests;

/// <summary>Комплексні UI-сценарії: кілька сторінок, кілька кроків і перевірка стану після кожного.</summary>
public class ComplexScenarioTests : UiTestBase
{
    private void OpenSessionDetails(string title)
    {
        Open("/Sessions", By.Id("sessions-table"));
        var row = RowContaining("sessions-table", title);
        row.FindElement(By.CssSelector(".col-title a")).Click();
        WaitTextIn(By.Id("page-title"), title);
    }

    private void BookPlayer(string playerName)
    {
        Select(By.Id("playerId"), playerName);
        Click(By.Id("btn-book"));
    }

    [Fact]
    public void FullBookingFlow_CreateSession_BookPlayer_SeeItInPlayerBookings()
    {
        // Arrange — створюємо нову гру через форму
        Open("/Sessions/Create", By.Id("session-form"));
        FillSessionForm("Пастка алхіміка", "Шахта 13", "Олег Мельник",
            DateTimeLocal(3, 11), duration: 60, places: 5, price: 180);
        WaitTextIn(By.Id("flash-success"), "Гру «Пастка алхіміка» збережено.");
        Assert.Equal("5", Driver.FindElement(By.Id("free-places")).Text);

        // Act — бронюємо місце для гравця зі сторінки гри
        BookPlayer("Тарас Гнатюк");

        // Assert — повідомлення, лічильник місць і список гравців
        WaitTextIn(By.Id("flash-success"), "Бронювання оформлено. До сплати: 180.00 грн.");
        Assert.Equal("4", Driver.FindElement(By.Id("free-places")).Text);
        Assert.Contains("Тарас Гнатюк", RowContaining("participants-table", "Тарас Гнатюк").Text);

        // Assert — бронювання видно на сторінці гравця
        Open("/Players", By.Id("players-table"));
        RowContaining("players-table", "Тарас Гнатюк").FindElement(By.LinkText("Бронювання")).Click();
        WaitTextIn(By.Id("page-title"), "Тарас Гнатюк");
        var booking = RowContaining("player-bookings-table", "Пастка алхіміка");
        Assert.Contains("Активний", booking.FindElement(By.CssSelector(".col-status")).Text);
        Assert.Equal("180.00 грн", booking.FindElement(By.CssSelector(".col-price")).Text);
    }

    [Fact]
    public void CapacityFlow_TakeLastPlace_NextIsRejected_CancelFreesPlace()
    {
        // Arrange — «Нічна зміна»: 2 місця, 1 вже заброньоване
        OpenSessionDetails("Нічна зміна");
        Assert.Equal("1", Driver.FindElement(By.Id("free-places")).Text);

        // Act 1 — займаємо останнє місце
        BookPlayer("Андрій Шевченко");
        WaitTextIn(By.Id("flash-success"), "Бронювання оформлено");
        Assert.Equal("0", Driver.FindElement(By.Id("free-places")).Text);

        // Act 2 — наступний гравець отримує відмову
        BookPlayer("Олена Петренко");
        var error = WaitVisible(By.Id("flash-error"));
        Assert.Equal("Вільних місць немає.", error.Text);
        Assert.DoesNotContain(Rows("participants-table"), r => r.Text.Contains("Олена Петренко"));

        // Act 3 — Андрій скасовує бронювання, місце звільняється, Олена бронює
        RowContaining("participants-table", "Андрій Шевченко").FindElement(By.CssSelector(".btn-cancel")).Click();
        WaitTextIn(By.Id("flash-success"), "Бронювання скасовано.");
        Assert.Equal("1", Driver.FindElement(By.Id("free-places")).Text);

        BookPlayer("Олена Петренко");

        // Assert
        WaitTextIn(By.Id("flash-success"), "Бронювання оформлено");
        Assert.Equal("0", Driver.FindElement(By.Id("free-places")).Text);
        Assert.Contains(Rows("participants-table"), r => r.Text.Contains("Олена Петренко"));
    }

    [Fact]
    public void RoomConflict_SecondSessionRejected_ThenSavedInAnotherRoom()
    {
        // Arrange — перша гра в «Шахті 13» о 10:00–11:00
        Open("/Sessions/Create", By.Id("session-form"));
        FillSessionForm("Код да Вінчі", "Шахта 13", "Олег Мельник",
            DateTimeLocal(4, 10), duration: 60, places: 4, price: 200);
        WaitVisible(By.Id("flash-success"));

        // Act 1 — друга гра в тій самій кімнаті о 10:30 (інший ведучий)
        Open("/Sessions/Create", By.Id("session-form"));
        FillSessionForm("Привид маяка", "Шахта 13", "Ірина Коваль",
            DateTimeLocal(4, 10, 30), duration: 45, places: 4, price: 150);

        // Assert 1 — помилка конфлікту із зазначенням гри, що вже стоїть у розкладі
        var errors = WaitVisible(By.Id("form-errors"));
        Assert.Contains("Кімната «Шахта 13» зайнята у цей час", errors.Text);
        Assert.Contains("Код да Вінчі", errors.Text);

        // Act 2 — у формі (дані збережені) змінюємо лише кімнату
        Select(By.Id("RoomId"), "Бейкер-стріт, 221Б");
        Click(By.Id("btn-save"));

        // Assert 2 — гра збережена, обидві є в розкладі на цей день
        WaitTextIn(By.Id("flash-success"), "Гру «Привид маяка» збережено.");
        Open("/Sessions", By.Id("sessions-table"));
        SetValue(By.Id("filter-date"), DateTime.Today.AddDays(4).ToString("yyyy-MM-dd"));
        Click(By.Id("btn-filter"));
        WaitUrlContains("date=");
        var titles = Driver.FindElements(By.CssSelector("#sessions-table .col-title")).Select(e => e.Text).ToList();
        Assert.Contains("Код да Вінчі", titles);
        Assert.Contains("Привид маяка", titles);
    }

    [Fact]
    public void CancellationRule_TooLateIsRejected_EarlyCancelSucceeds()
    {
        // Arrange — у Андрія є бронювання на «Втечу з орбіти», що починається за годину
        Open("/Players", By.Id("players-table"));
        RowContaining("players-table", "Андрій Шевченко").FindElement(By.LinkText("Бронювання")).Click();
        WaitTextIn(By.Id("page-title"), "Андрій Шевченко");

        // Act 1 — спроба скасувати менш ніж за 2 години
        RowContaining("player-bookings-table", "Втеча з орбіти").FindElement(By.CssSelector(".btn-cancel")).Click();

        // Assert 1 — відмова, бронювання лишається активним
        var error = WaitVisible(By.Id("flash-error"));
        Assert.Equal("Скасування можливе не пізніше ніж за 2 години до початку гри.", error.Text);
        Assert.Contains("Активний", RowContaining("player-bookings-table", "Втеча з орбіти").Text);

        // Act 2 — бронюємо «Таємницю бібліотеки» (через 10 днів) і одразу скасовуємо
        OpenSessionDetails("Таємниця бібліотеки");
        BookPlayer("Андрій Шевченко");
        WaitTextIn(By.Id("flash-success"), "Бронювання оформлено");
        Open("/Bookings", By.Id("bookings-table"));
        RowContaining("bookings-table", "Таємниця бібліотеки").FindElement(By.CssSelector(".btn-cancel")).Click();

        // Assert 2 — скасування успішне, статус змінено
        WaitTextIn(By.Id("flash-success"), "Бронювання скасовано.");
        var library = RowContaining("bookings-table", "Таємниця бібліотеки");
        Assert.Contains("Скасовано", library.FindElement(By.CssSelector(".col-status")).Text);
        Assert.Empty(library.FindElements(By.CssSelector(".btn-cancel")));
    }

    [Fact]
    public void Discounts_ClubCardEarlyBookingCapped_StandardEarlyBooking10Percent()
    {
        // Arrange — «Таємниця бібліотеки» за 10 днів, базова ціна 220 грн
        OpenSessionDetails("Таємниця бібліотеки");
        Assert.Equal("220.00 грн", Driver.FindElement(By.Id("base-price")).Text);

        // Act 1 — попередній розрахунок для гравчині з клубною картою (20 % + 10 % → максимум 25 %)
        Select(By.Id("playerId"), "Олена Петренко");
        WaitTextIn(By.Id("price-quote"), "знижка 25 %");
        Assert.Contains("165.00 грн", Driver.FindElement(By.Id("price-quote")).Text);
        Click(By.Id("btn-book"));

        // Assert 1
        WaitTextIn(By.Id("flash-success"), "До сплати: 165.00 грн.");

        // Act 2 — гравець без карти отримує лише знижку за раннє бронювання
        BookPlayer("Тарас Гнатюк");

        // Assert 2
        WaitTextIn(By.Id("flash-success"), "До сплати: 198.00 грн.");
        Assert.Equal("165.00 грн",
            RowContaining("participants-table", "Олена Петренко").FindElement(By.CssSelector(".col-price")).Text);
        Assert.Equal("198.00 грн",
            RowContaining("participants-table", "Тарас Гнатюк").FindElement(By.CssSelector(".col-price")).Text);
    }
}
