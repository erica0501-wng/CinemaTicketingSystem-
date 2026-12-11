using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

// Admin landing page: summary cards + quick links. Read-only, uses existing tables.
[Authorize(Roles = Roles.Admin)]
public class AdminController(DB db) : Controller
{
    // GET: Admin
    public IActionResult Index()
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var now = DateTime.Now;

        ViewBag.TodayBookings = db.Bookings.Count(b => b.PaidAt >= today && b.PaidAt < tomorrow);
        ViewBag.TodayRevenue = db.Bookings
            .Where(b => b.PaidAt >= today && b.PaidAt < tomorrow)
            .Sum(b => (decimal?)b.TotalAmount) ?? 0m;
        ViewBag.MemberCount = db.Members.Count();
        ViewBag.AdminCount = db.Admins.Count();
        ViewBag.BlockedCount = db.Users.Count(u => u.IsBlocked);
        ViewBag.UpcomingShowtimes = db.Showtimes
            .Count(s => s.StartTime >= now && s.Status == ShowtimeStatus.Scheduled);
        ViewBag.NowShowing = db.Movies.Count(m => m.Status == MovieStatus.NowShowing);
        ViewBag.PendingBookings = db.Bookings.Count(b => b.Status == BookingStatus.Pending);

        var recent = db.ActivityLogs.AsNoTracking()
            .OrderByDescending(l => l.Time)
            .Take(8)
            .ToList();

        return View(recent);
    }
}
