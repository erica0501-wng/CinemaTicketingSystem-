using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 3: Movie Management
// PIC: Erica Wong Xiao Yun
// Public : Movie listing & detail, filtering, AJAX search/sort/paging,
//          available cinemas & showtimes, seat availability, QR scan to search
// Admin  : Movie CRUD, poster upload/crop/rotate/webcam,
//          multiple photos + drag-and-drop upload
// ============================================================================
public class MovieController : Controller
{
    // GET: Movie/Index  (public movie listing)
    public IActionResult Index()
    {
        return View("ComingSoon");
    }

    // GET: Movie/Detail/1
    public IActionResult Detail(int id)
    {
        return View("ComingSoon");
    }

    // GET: Movie/Showtimes  (available cinemas & showtimes)
    public IActionResult Showtimes()
    {
        return View("ComingSoon");
    }

    // GET: Movie/Manage  (admin movie maintenance)
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Manage()
    {
        return View("ComingSoon");
    }
}
