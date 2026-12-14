using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

[Authorize(Roles = Roles.Admin)]
[AutoValidateAntiforgeryToken]
public class ReportController(DB db) : Controller
{
    public IActionResult Index(DateTime? from, DateTime? to, int? cinemaId, ReportSection[]? sections = null) =>
        View(BuildReport(from, to, cinemaId, sections));

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Download(DateTime? from, DateTime? to, int? cinemaId, ReportSection[]? sections = null)
    {
        var report = BuildReport(from, to, cinemaId, sections);
        if (ViewBag.ReportError != null) return View(nameof(Index), report);

        if (report.Sections == ReportSection.None)
        {
            ViewBag.ReportError = "Select at least one PDF section.";
            return View(nameof(Index), report);
        }

        var cinema = report.Cinemas.SingleOrDefault(item => item.Id == report.CinemaId);
        var label = cinema == null ? "All cinemas" : $"{cinema.Name}, {cinema.State}";
        var name = $"CineHub-Sales-{report.From:yyyy-MM-dd}-to-{report.To:yyyy-MM-dd}.pdf";
        return File(SalesReportPdf.Create(report, label), "application/pdf", name);
    }

    private SalesReport BuildReport(DateTime? from, DateTime? to, int? cinemaId, ReportSection[]? sections)
    {
        var today = DateTime.Today;
        var start = from?.Date ?? new DateTime(today.Year, 1, 1);
        var end = to?.Date ?? today;
        var cinemas = db.Cinemas.AsNoTracking().OrderBy(c => c.Name).ThenBy(c => c.State)
            .Select(c => new ReportCinema(c.Id, c.Name, c.State)).ToList();
        var selected = sections is { Length: > 0 }
            ? sections.Aggregate(ReportSection.None, (current, section) => current | section) & ReportSection.All
            : ReportSection.All;
        var model = new SalesReport
        {
            From = start, To = end, CinemaId = cinemaId, Cinemas = cinemas, Sections = selected
        };
        if (start > end || end == DateTime.MaxValue.Date || !ModelState.IsValid)
        {
            ViewBag.ReportError = "Enter a valid payment date range.";
            return model;
        }
        if (cinemaId != null && cinemas.All(cinema => cinema.Id != cinemaId))
        {
            ViewBag.ReportError = "Select a cinema from the list.";
            return model;
        }

        var until = end.AddDays(1);
        // No-refund cancellations retain their paid timestamp and gross sales.
        var sales = db.Bookings.AsNoTracking().Where(b => b.PaidAt >= start && b.PaidAt < until);
        if (cinemaId != null)
            sales = sales.Where(b => b.Showtime.Hall.CinemaId == cinemaId);

        model.Daily = sales.GroupBy(b => b.PaidAt!.Value.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailySales(g.Key, g.Count(), g.Sum(b => b.TotalAmount))).ToList();
        var monthlyTotals = model.Daily.GroupBy(day => new DateTime(day.Date.Year, day.Date.Month, 1))
            .ToDictionary(group => group.Key,
                group => new MonthlySales(group.Key, group.Sum(day => day.Bookings), group.Sum(day => day.Amount)));
        var lastMonth = new DateTime(end.Year, end.Month, 1);
        for (var month = new DateTime(start.Year, start.Month, 1); ; month = month.AddMonths(1))
        {
            model.Monthly.Add(monthlyTotals.GetValueOrDefault(month) ?? new MonthlySales(month, 0, 0));
            if (month == lastMonth) break;
        }

        model.Locations = sales.GroupBy(b => new
            { b.Showtime.Hall.CinemaId, b.Showtime.Hall.Cinema.Name, b.Showtime.Hall.Cinema.State })
            .Select(g => new LocationSales(g.Key.Name, g.Key.State, g.Count(), g.Sum(b => b.TotalAmount)))
            .ToList().OrderByDescending(location => location.Amount).ThenBy(location => location.Name).ToList();
        var movieTotals = sales.GroupBy(b => new { b.Showtime.MovieId, b.Showtime.Movie.Title })
            .Select(g => new { g.Key.MovieId, g.Key.Title, Amount = g.Sum(b => b.TotalAmount) }).ToList();
        var ticketTotals = sales.SelectMany(b => b.Tickets)
            .GroupBy(t => t.Booking.Showtime.MovieId)
            .Select(g => new { MovieId = g.Key, Tickets = g.Count() })
            .ToDictionary(row => row.MovieId, row => row.Tickets);
        model.Movies = movieTotals.Select(row => new MovieSales(row.Title, ticketTotals.GetValueOrDefault(row.MovieId), row.Amount))
            .OrderByDescending(row => row.Tickets).ThenBy(row => row.Title).ToList();
        model.Customers = sales.GroupBy(b => new { b.MemberId, b.Member.Name, b.Member.Email })
            .Select(g => new CustomerSales(g.Key.Name, g.Key.Email, g.Count(),
                g.Sum(b => b.Status == BookingStatus.Cancelled ? 1 : 0), g.Sum(b => b.TotalAmount))).ToList()
            .OrderByDescending(row => row.Amount).ThenBy(row => row.Name).ToList();
        return model;
    }


    public IActionResult Verify() => View();

    [HttpPost]
    [RequestSizeLimit(1024 * 1024)]
    public IActionResult Scan(IFormFile? frame)
    {
        if (frame == null) return BadRequest();
        var code = TicketQrReader.Read(frame);
        if (code == null) return Json(new { detected = false });
        if (!Guid.TryParse(code, out var qr))
            return Json(new { detected = true, accepted = false, message = "This QR code is not a CineHub ticket." });

        var ticket = db.Tickets.AsNoTracking().Include(t => t.Seat)
            .Include(t => t.Booking).ThenInclude(b => b.Showtime).ThenInclude(s => s.Movie)
            .SingleOrDefault(t => t.QrCode == qr);
        if (ticket == null)
            return Json(new { detected = true, accepted = false, message = "Ticket was not found." });

        var now = DateTime.Now;
        var changed = db.Tickets.Where(t => t.Id == ticket.Id && t.CheckedInAt == null &&
            t.Booking.Status == BookingStatus.Paid && t.Booking.Showtime.Status == ShowtimeStatus.Scheduled &&
            t.Booking.Showtime.EndTime > now)
            .ExecuteUpdate(set => set.SetProperty(t => t.CheckedInAt, now));

        var message = changed == 1 ? "Ticket checked in." :
            ticket.Booking.Status != BookingStatus.Paid || ticket.Booking.Showtime.Status != ShowtimeStatus.Scheduled ||
            ticket.Booking.Showtime.EndTime <= now ? "Ticket is no longer valid." :
            "Ticket has already been checked in or is no longer valid.";
        var showtime = ticket.Booking.Showtime;
        var details = $"{showtime.Movie.Title} · Seat {ticket.Seat.Code} · {showtime.StartTime:g}";
        return Json(new { detected = true, accepted = changed == 1, message, ticket = details });
    }
}
