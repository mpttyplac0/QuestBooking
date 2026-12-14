using QuestBooking.Data;
using QuestBooking.Services;
using Microsoft.AspNetCore.Mvc;

namespace QuestBooking.Controllers;

public class HomeController : Controller
{
    private readonly ISessionRepository _sessions;
    private readonly IClock _clock;

    public HomeController(ISessionRepository sessions, IClock clock)
    {
        _sessions = sessions;
        _clock = clock;
    }

    /// <summary>Головна: найближчі ігри на 7 днів.</summary>
    public async Task<IActionResult> Index()
    {
        var now = _clock.Now;
        var upcoming = (await _sessions.GetAllAsync())
            .Where(s => s.EndTime > now && s.StartTime < now.AddDays(7))
            .ToList();
        ViewBag.Now = now;
        return View(upcoming);
    }

    public IActionResult Error() => View();
}

/// <summary>Службовий контролер для UI-тестів: скидає БД до початкових даних. Працює лише в середовищі Testing.</summary>
public class TestingController : Controller
{
    private readonly QuestDbContext _db;
    private readonly IWebHostEnvironment _env;

    public TestingController(QuestDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpGet("/testing/reset")]
    public IActionResult Reset()
    {
        if (!_env.IsEnvironment("Testing")) return NotFound();
        _db.Database.EnsureDeleted();
        _db.Database.EnsureCreated();
        DbSeeder.Seed(_db, DateTime.Now);
        return Content("reset-ok");
    }
}
