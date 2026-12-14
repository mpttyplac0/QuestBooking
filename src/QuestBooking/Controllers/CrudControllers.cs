using QuestBooking.Data;
using QuestBooking.Models;
using Microsoft.AspNetCore.Mvc;

namespace QuestBooking.Controllers;

public class RoomsController : Controller
{
    private readonly IRepository<Room> _rooms;
    private readonly ISessionRepository _sessions;

    public RoomsController(IRepository<Room> rooms, ISessionRepository sessions)
    {
        _rooms = rooms;
        _sessions = sessions;
    }

    public async Task<IActionResult> Index() => View((await _rooms.GetAllAsync()).OrderBy(h => h.Name).ToList());

    public IActionResult Create() => View("Edit", new Room { Capacity = 6 });

    public async Task<IActionResult> Edit(int id)
    {
        var room = await _rooms.GetByIdAsync(id);
        return room == null ? NotFound() : View(room);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Room room)
    {
        if (!ModelState.IsValid) return View("Edit", room);

        if (room.Id == 0) await _rooms.AddAsync(room);
        else await _rooms.UpdateAsync(room);

        TempData["Success"] = $"Кімнату «{room.Name}» збережено.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var room = await _rooms.GetByIdAsync(id);
        if (room == null) return NotFound();

        if (await _sessions.AnyForRoomAsync(id))
        {
            TempData["Error"] = $"Неможливо видалити кімнату «{room.Name}»: у ній заплановані ігри.";
            return RedirectToAction(nameof(Index));
        }

        await _rooms.DeleteAsync(room);
        TempData["Success"] = $"Кімнату «{room.Name}» видалено.";
        return RedirectToAction(nameof(Index));
    }
}

public class GameMastersController : Controller
{
    private readonly IRepository<GameMaster> _gameMasters;
    private readonly ISessionRepository _sessions;

    public GameMastersController(IRepository<GameMaster> gameMasters, ISessionRepository sessions)
    {
        _gameMasters = gameMasters;
        _sessions = sessions;
    }

    public async Task<IActionResult> Index() => View((await _gameMasters.GetAllAsync()).OrderBy(t => t.FullName).ToList());

    public IActionResult Create() => View("Edit", new GameMaster());

    public async Task<IActionResult> Edit(int id)
    {
        var t = await _gameMasters.GetByIdAsync(id);
        return t == null ? NotFound() : View(t);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(GameMaster gameMaster)
    {
        if (!ModelState.IsValid) return View("Edit", gameMaster);

        if (gameMaster.Id == 0) await _gameMasters.AddAsync(gameMaster);
        else await _gameMasters.UpdateAsync(gameMaster);

        TempData["Success"] = $"Ведучого {gameMaster.FullName} збережено.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await _gameMasters.GetByIdAsync(id);
        if (t == null) return NotFound();

        if (await _sessions.AnyForGameMasterAsync(id))
        {
            TempData["Error"] = $"Неможливо видалити ведучого {t.FullName}: за ним закріплені ігри.";
            return RedirectToAction(nameof(Index));
        }

        await _gameMasters.DeleteAsync(t);
        TempData["Success"] = $"Ведучого {t.FullName} видалено.";
        return RedirectToAction(nameof(Index));
    }
}

public class PlayersController : Controller
{
    private readonly IRepository<Player> _players;
    private readonly IBookingRepository _bookings;

    public PlayersController(IRepository<Player> players, IBookingRepository bookings)
    {
        _players = players;
        _bookings = bookings;
    }

    public async Task<IActionResult> Index() => View((await _players.GetAllAsync()).OrderBy(m => m.FullName).ToList());

    public IActionResult Create() => View("Edit", new Player { Phone = "+380" });

    public async Task<IActionResult> Edit(int id)
    {
        var m = await _players.GetByIdAsync(id);
        return m == null ? NotFound() : View(m);
    }

    /// <summary>Сторінка «Бронювання гравця».</summary>
    public async Task<IActionResult> Bookings(int id)
    {
        var m = await _players.GetByIdAsync(id);
        if (m == null) return NotFound();
        ViewBag.Player = m;
        return View(await _bookings.GetByPlayerAsync(id));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Player player)
    {
        if (!ModelState.IsValid) return View("Edit", player);

        if (player.Id == 0) await _players.AddAsync(player);
        else await _players.UpdateAsync(player);

        TempData["Success"] = $"Гравця {player.FullName} збережено.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var m = await _players.GetByIdAsync(id);
        if (m == null) return NotFound();
        await _players.DeleteAsync(m);
        TempData["Success"] = $"Гравця {m.FullName} видалено.";
        return RedirectToAction(nameof(Index));
    }
}
