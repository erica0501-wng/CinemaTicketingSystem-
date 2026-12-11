using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Homepage — movie showcase (part of Module 3: Movie Management)
// PIC: Erica Wong Xiao Yun
// - Movie showtimes carousel (Now Showing / Coming Soon)
// - Top 6 movies ranking (by tickets sold)
// ============================================================================
public class HomeController(DB db) : Controller
{
    // GET: Home/Index
    public IActionResult Index()
    {
        var now = DateTime.Now;

        // Now Showing
        var nowShowing = db.Movies.Include(m => m.Genre).Where(m => m.Status == MovieStatus.NowShowing);

        var vm = new HomeVM
        {
            NowShowing = nowShowing.OrderByDescending(m => m.ReleaseDate).ToList(),

            ComingSoon = db.Movies
                           .Include(m => m.Genre)
                           .Where(m => m.Status == MovieStatus.ComingSoon)
                           .OrderBy(m => m.ReleaseDate)
                           .ToList(),

            // Ranking: most tickets sold, then most upcoming showtimes, then newest
            Top6 = db.Movies
                      .Where(m => m.Status != MovieStatus.Ended)
                      .Select(m => new TopMovie
                      {
                          Movie = m,
                          Tickets = m.Showtimes.SelectMany(s => s.Bookings)
                                               .Where(b => b.Status != BookingStatus.Cancelled)
                                               .SelectMany(b => b.Tickets)
                                               .Count(),
                          Showtimes = m.Showtimes.Count(s => s.Status == ShowtimeStatus.Scheduled && s.StartTime > now),
                      })
                      .OrderByDescending(x => x.Tickets)
                      .ThenByDescending(x => x.Showtimes)
                      .ThenByDescending(x => x.Movie.ReleaseDate)
                      .Take(6)
                      .ToList(),
        };

        return View(vm);
    }

    // GET: Home/Error
    public IActionResult Error()
    {
        return View();
    }
}
