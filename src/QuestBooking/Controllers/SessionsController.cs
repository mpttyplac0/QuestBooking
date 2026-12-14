using QuestBooking.Data;
using QuestBooking.Models;
using QuestBooking.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace QuestBooking.Controllers;

public class SessionsController : Controller
{
    private readonly ISessionRepository _sessions;
    private readonly IRepository<Room> _rooms;
    private readonly IRepository<GameMaster> _gameMasters;
    private readonly IRepository<Player> _players;
    private readonly ISchedulingService _scheduling;
    private readonly IBookingService _booking;
    private readonly IPricingService _pricing;
    private readonly IClock _clock;

    public SessionsController(ISessionRepository sessions, IRepository<Room> rooms, IRepository<GameMaster> gameMasters,
        IRepository<Player> players, ISchedulingService scheduling, IBookingService booking,
        IPricingService pricing, IClock clock)
    {
        _sessions = sessions;
        _rooms = rooms;
        _gameMasters = gameMasters;
        _players = players;
        _scheduling = scheduling;
        _booking = booking;
        _pricing = pricing;
        _clock = clock;
    }

    /// <summary>Розклад з фільтрами за кімнатою і датою.</summary>
    public async Task<IActionResult> Index(int? roomId, DateTime? date)
    {
        var all = await _sessions.GetAllAsync();
        var list = all.AsEnumerable();
        if (roomId is > 0) list = list.Where(s => s.RoomId == roomId);
        if (date.HasValue) list = list.Where(s => s.StartTime.Date == date.Value.Date);

        ViewBag.Rooms = new SelectList(await _rooms.GetAllAsync(), "Id", "Name", roomId);
        ViewBag.RoomId = roomId;
        ViewBag.Date = date?.ToString("yyyy-MM-dd");
        ViewBag.Now = _clock.Now;
        return View(list.ToList());
    }

    public async Task<IActionResult> Details(int id)
    {
        var s = await _sessions.GetByIdAsync(id);
        if (s == null) return NotFound();

        ViewBag.FreePlaces = await _booking.GetFreePlacesAsync(s);
        ViewBag.Players = new SelectList((await _players.GetAllAsync()).OrderBy(m => m.FullName), "Id", "FullName");
        ViewBag.Now = _clock.Now;
        return View(s);
    }

    public async Task<IActionResult> Create()
    {
        await FillListsAsync();
        var start = _clock.Now.Date.AddDays(1).AddHours(10);
        return View("Edit", new GameSession { StartTime = start });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var s = await _sessions.GetByIdAsync(id);
        if (s == null) return NotFound();
        await FillListsAsync();
        return View(s);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(GameSession session)
    {
        if (ModelState.IsValid)
        {
            var result = session.Id == 0
                ? await _scheduling.CreateSessionAsync(session)
                : await _scheduling.UpdateSessionAsync(session);

            if (result.Succeeded)
            {
                TempData["Success"] = $"Гру «{session.Title}» збережено.";
                return RedirectToAction(nameof(Details), new { id = session.Id });
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        await FillListsAsync();
        return View("Edit", session);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _sessions.GetByIdAsync(id);
        if (s == null) return NotFound();

        var result = await _scheduling.DeleteSessionAsync(id);
        if (result.Succeeded) TempData["Success"] = $"Гру «{s.Title}» видалено.";
        else TempData["Error"] = result.Error;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Попередній розрахунок ціни для обраного гравця (AJAX).</summary>
    [HttpGet]
    public async Task<IActionResult> Quote(int id, int playerId)
    {
        var s = await _sessions.GetByIdAsync(id);
        var m = await _players.GetByIdAsync(playerId);
        if (s == null || m == null) return NotFound();
        var now = _clock.Now;
        return Json(new
        {
            price = _pricing.CalculatePrice(s.Price, m.Card, s.StartTime, now),
            discountPercent = (int)(_pricing.GetDiscount(m.Card, s.StartTime, now) * 100)
        });
    }

    private async Task FillListsAsync()
    {
        ViewBag.Rooms = new SelectList((await _rooms.GetAllAsync()).OrderBy(h => h.Name), "Id", "Name");
        ViewBag.GameMasters = new SelectList((await _gameMasters.GetAllAsync()).OrderBy(t => t.FullName), "Id", "FullName");
    }
}
