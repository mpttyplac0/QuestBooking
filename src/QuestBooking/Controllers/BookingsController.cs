using QuestBooking.Data;
using QuestBooking.Services;
using Microsoft.AspNetCore.Mvc;

namespace QuestBooking.Controllers;

public class BookingsController : Controller
{
    private readonly IBookingService _booking;
    private readonly IBookingRepository _bookings;

    public BookingsController(IBookingService booking, IBookingRepository bookings)
    {
        _booking = booking;
        _bookings = bookings;
    }

    public async Task<IActionResult> Index() => View(await _bookings.GetAllAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int sessionId, int playerId)
    {
        if (playerId <= 0)
        {
            TempData["Error"] = "Оберіть гравця для бронювання.";
            return RedirectToAction("Details", "Sessions", new { id = sessionId });
        }

        var result = await _booking.BookAsync(sessionId, playerId);
        if (result.Succeeded)
            TempData["Success"] = $"Бронювання оформлено. До сплати: {result.Value!.PaidPrice:0.00} грн.";
        else
            TempData["Error"] = result.Error;

        return RedirectToAction("Details", "Sessions", new { id = sessionId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? returnUrl)
    {
        var result = await _booking.CancelAsync(id);
        if (result.Succeeded) TempData["Success"] = "Бронювання скасовано.";
        else TempData["Error"] = result.Error;

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(Index));
    }
}
