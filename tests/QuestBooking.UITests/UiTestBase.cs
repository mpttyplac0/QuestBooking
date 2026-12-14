using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Remote;
using OpenQA.Selenium.Support.UI;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace QuestBooking.UITests;

/// <summary>
/// Базовий клас UI-тестів. Кожен тест отримує власний браузер і скидає БД застосунку
/// до початкових даних (GET /testing/reset), тому тести незалежні один від одного.
/// Застосунок має бути запущений у середовищі Testing:
///   dotnet run --project src/QuestBooking --launch-profile testing
/// </summary>
public abstract class UiTestBase : IDisposable
{
    protected static readonly string BaseUrl =
        (Environment.GetEnvironmentVariable("QUEST_BASE_URL") ?? "http://localhost:5099").TrimEnd('/');

    protected readonly IWebDriver Driver;
    protected readonly WebDriverWait Wait;

    protected UiTestBase()
    {
        var options = new ChromeOptions();
        if (Environment.GetEnvironmentVariable("QUEST_HEADED") != "1")
            options.AddArgument("--headless=new");
        options.AddArgument("--window-size=1366,900");
        options.AddArgument("--no-sandbox");
        options.AddArgument("--lang=uk");

        // Якщо задано CHROMEDRIVER_URL — підключаємось до вже запущеного chromedriver,
        // інакше Selenium Manager сам знаходить драйвер під встановлений Chrome.
        var remote = Environment.GetEnvironmentVariable("CHROMEDRIVER_URL");
        Driver = string.IsNullOrEmpty(remote)
            ? new ChromeDriver(options)
            : new RemoteWebDriver(new Uri(remote), options);

        Wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(10));
        Wait.IgnoreExceptionTypes(typeof(NoSuchElementException), typeof(StaleElementReferenceException));

        ResetDatabase();
    }

    private void ResetDatabase()
    {
        Driver.Navigate().GoToUrl($"{BaseUrl}/testing/reset");
        Wait.Until(d => d.PageSource.Contains("reset-ok"));
    }

    // ---------- Допоміжні методи з явними очікуваннями ----------

    protected void Open(string relativeUrl, By readyMarker)
    {
        Driver.Navigate().GoToUrl(BaseUrl + relativeUrl);
        WaitVisible(readyMarker);
    }

    protected IWebElement WaitVisible(By by) =>
        Wait.Until(d =>
        {
            var el = d.FindElement(by);
            return el.Displayed ? el : null;
        })!;

    protected void WaitUrlContains(string fragment) => Wait.Until(d => d.Url.Contains(fragment));

    protected void WaitTextIn(By by, string text) => Wait.Until(d => d.FindElement(by).Text.Contains(text));

    protected void Type(By by, string value)
    {
        var el = WaitVisible(by);
        el.Clear();
        el.SendKeys(value);
    }

    /// <summary>Значення для date/datetime-local задаємо через JS, бо формат введення залежить від локалі браузера.</summary>
    protected void SetValue(By by, string value)
    {
        var el = WaitVisible(by);
        ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].value = arguments[1];", el, value);
    }

    protected void Select(By by, string visibleText) =>
        new SelectElement(WaitVisible(by)).SelectByText(visibleText);

    protected void Click(By by) => Wait.Until(d =>
    {
        var el = d.FindElement(by);
        if (!el.Displayed || !el.Enabled) return false;
        el.Click();
        return true;
    });

    protected IReadOnlyList<IWebElement> Rows(string tableId) =>
        Driver.FindElements(By.CssSelector($"#{tableId} tbody tr"));

    protected IWebElement RowContaining(string tableId, string text) =>
        Wait.Until(d => d.FindElements(By.CssSelector($"#{tableId} tbody tr"))
            .FirstOrDefault(r => r.Text.Contains(text)))!;

    /// <summary>Дата у форматі для datetime-local: через n днів від сьогодні, у заданий час.</summary>
    protected static string DateTimeLocal(int daysFromToday, int hour, int minute = 0) =>
        DateTime.Today.AddDays(daysFromToday).AddHours(hour).AddMinutes(minute).ToString("yyyy-MM-ddTHH:mm");

    /// <summary>Створює гру через форму і повертає на сторінку, що відкрилась після збереження.</summary>
    protected void FillSessionForm(string title, string room, string gameMaster, string start,
        int duration, int places, decimal price)
    {
        Type(By.Id("Title"), title);
        Select(By.Id("RoomId"), room);
        Select(By.Id("GameMasterId"), gameMaster);
        SetValue(By.Id("StartTime"), start);
        Type(By.Id("DurationMinutes"), duration.ToString());
        Type(By.Id("MaxParticipants"), places.ToString());
        Type(By.Id("Price"), price.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Click(By.Id("btn-save"));
    }

    public void Dispose()
    {
        Driver.Quit();
        Driver.Dispose();
        GC.SuppressFinalize(this);
    }
}
