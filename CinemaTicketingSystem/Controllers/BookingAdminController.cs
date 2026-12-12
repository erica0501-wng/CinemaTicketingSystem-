using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

[Authorize(Roles = Roles.Admin)]
[AutoValidateAntiforgeryToken]
public class BookingAdminController(DB db, BookingMessages messages) : Controller
{
    [HttpGet("/Booking/Manage")]
    public IActionResult Index(string? search, string? status, string? sort, string? dir, int page = 1)
    {
        var query = db.Bookings.AsNoTracking().Include(b => b.Member)
            .Include(b => b.Showtime).ThenInclude(s => s.Movie).AsQueryable();
        search = search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            int.TryParse(search.TrimStart('#'), out var id);
            query = query.Where(b => b.Id == id || b.Member.Name.Contains(search) ||
                b.Member.Email.Contains(search) || b.Showtime.Movie.Title.Contains(search));
        }

        if (BookingStatus.All.Contains(status)) query = query.Where(b => b.Status == status);
        var sorted = (sort, dir) switch
        {
            ("member", "asc") => query.OrderBy(b => b.Member.Name),
            ("member", _) => query.OrderByDescending(b => b.Member.Name),
            ("movie", "asc") => query.OrderBy(b => b.Showtime.Movie.Title),
            ("movie", _) => query.OrderByDescending(b => b.Showtime.Movie.Title),
            ("total", "asc") => query.OrderBy(b => b.TotalAmount),
            ("total", _) => query.OrderByDescending(b => b.TotalAmount),
            (_, "asc") => query.OrderBy(b => b.BookingTime),
            _ => query.OrderByDescending(b => b.BookingTime)
        };
        var model = PagedList<Booking>.Create(sorted.ThenByDescending(b => b.Id), page, 15);
        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Sort = sort ?? "date";
        ViewBag.Dir = dir ?? "desc";
        return Request.Headers.XRequestedWith == "XMLHttpRequest" ? PartialView("_List", model) : View(model);
    }

    public IActionResult Detail(int id)
    {
        var booking = db.Bookings.AsNoTracking().Details().SingleOrDefault(b => b.Id == id);
        return booking == null ? NotFound() : View(booking);
    }

    [HttpPost]
    public IActionResult Cancel(int id)
    {
        var booking = db.Bookings.AsNoTracking().Include(b => b.Member)
            .Include(b => b.Showtime).ThenInclude(showtime => showtime.Movie).SingleOrDefault(b => b.Id == id);
        if (booking == null) return NotFound();

        TempData["Info"] = db.CancelPaid(id) == 0
            ? "Only paid, unused bookings for upcoming showtimes can be cancelled."
            : messages.Cancelled(booking)
                ? "Booking cancelled. No refund was issued."
                : "Booking cancelled. No refund was issued. The cancellation email could not be sent.";
        return RedirectToAction(nameof(Detail), new { id });
    }
}
