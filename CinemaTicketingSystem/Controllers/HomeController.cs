using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

public class HomeController(DB db) : Controller
{
    // GET: Home/Index
    public IActionResult Index()
    {
        var m = db.Movies
                  .Where(m => m.Status == MovieStatus.NowShowing)
                  .OrderByDescending(m => m.ReleaseDate)
                  .ToList();

        return View(m);
    }

    // GET: Home/Error
    public IActionResult Error()
    {
        return View();
    }
}
