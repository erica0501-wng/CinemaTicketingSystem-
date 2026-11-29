using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 5: Showtime Management
// PIC: Erica Wong Xiao Yun
// TODO: Showtime CRUD, assign movie to hall, date/time selection,
//       pricing by seat category, status, AJAX search/sort/paging,
//       e-receipt email, SMS notification
// ============================================================================
[Authorize(Roles = Roles.Admin)]
public class ShowtimeController : Controller
{
    // GET: Showtime/Index
    public IActionResult Index()
    {
        return View("ComingSoon");
    }
}
