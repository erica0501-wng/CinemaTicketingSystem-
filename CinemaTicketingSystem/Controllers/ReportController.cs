using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

[Authorize(Roles = Roles.Admin)]
[AutoValidateAntiforgeryToken]
public class ReportController(DB db) : Controller
{
    public IActionResult Index(DateTime? from, DateTime? to)
    {
        var today = DateTime.Today;
        var start = from?.Date ?? today.AddDays(1 - today.Day);
        var end = to?.Date ?? today;
        ViewBag.FromDate = start;
        ViewBag.ToDate = end;

        var model = new SalesReport();
        if (start > end || end == DateTime.MaxValue.Date || !ModelState.IsValid)
        {
            ViewBag.ReportError = "Enter a valid date range.";
            return View(model);
        }

        var until = end.AddDays(1);
        // PaidAt is retained on no-refund cancellations. Revenue is cash collected.
        var sales = db.Bookings.AsNoTracking().Where(b => b.PaidAt >= start && b.PaidAt < until);
        model.Daily = sales.GroupBy(b => b.PaidAt!.Value.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailySales(g.Key, g.Count(), g.Sum(b => b.TotalAmount))).ToList();
        var movieTotals = sales.GroupBy(b => new { b.Showtime.MovieId, b.Showtime.Movie.Title })
            .Select(g => new { g.Key.MovieId, g.Key.Title, Amount = g.Sum(b => b.TotalAmount) }).ToList();
        var ticketTotals = db.Tickets.AsNoTracking()
            .Where(t => t.Booking.PaidAt >= start && t.Booking.PaidAt < until)
            .GroupBy(t => t.Booking.Showtime.MovieId)
            .Select(g => new { MovieId = g.Key, Tickets = g.Count() })
            .ToDictionary(row => row.MovieId, row => row.Tickets);
        model.Movies = movieTotals.Select(row => new MovieSales(row.Title, ticketTotals.GetValueOrDefault(row.MovieId), row.Amount))
            .OrderByDescending(row => row.Tickets).ThenBy(row => row.Title).ToList();
        model.Customers = sales.GroupBy(b => new { b.MemberId, b.Member.Name, b.Member.Email })
            .Select(g => new CustomerSales(g.Key.Name, g.Key.Email, g.Count(),
                g.Sum(b => b.Status == BookingStatus.Cancelled ? 1 : 0), g.Sum(b => b.TotalAmount))).ToList()
            .OrderByDescending(row => row.Amount).ThenBy(row => row.Name).ToList();
        return View(model);
    }

    public IActionResult Verify() => View();

    [HttpPost]
    [RequestSizeLimit(TicketQrReader.MaxImageBytes + 64 * 1024)]
    public IActionResult Verify(string? code, IFormFile? image = null)
    {
        if (image != null)
        {
            code = TicketQrReader.Read(image);
            if (!Guid.TryParse(code, out _))
            {
                ViewBag.Result = "No ticket QR code could be read. Upload a clear PNG or JPEG up to 8 MB and 16 megapixels.";
                return View();
            }
        }

        if (!Guid.TryParse(code, out var qr))
        {
            ViewBag.Result = "Enter a valid ticket QR code.";
            return View();
        }

        var ticket = db.Tickets.AsNoTracking().Include(t => t.Seat)
            .Include(t => t.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Movie)
            .SingleOrDefault(t => t.QrCode == qr);
        if (ticket == null)
        {
            ViewBag.Result = "Ticket code was not found.";
            return View();
        }

        var now = DateTime.Now;
        var changed = db.Tickets.Where(t => t.Id == ticket.Id && t.CheckedInAt == null &&
            t.Booking.Status == BookingStatus.Paid && t.Booking.Showtime.Status == ShowtimeStatus.Scheduled &&
            t.Booking.Showtime.EndTime > now)
            .ExecuteUpdate(set => set.SetProperty(t => t.CheckedInAt, now));

        ViewBag.Accepted = changed == 1;
        ViewBag.Result = changed == 1 ? "Ticket checked in." :
            ticket.Booking.Status != BookingStatus.Paid || ticket.Booking.Showtime.Status != ShowtimeStatus.Scheduled ||
            ticket.Booking.Showtime.EndTime <= now ? "Ticket is no longer valid." :
            "Ticket has already been checked in or is no longer valid.";
        return View(ticket);
    }
}
