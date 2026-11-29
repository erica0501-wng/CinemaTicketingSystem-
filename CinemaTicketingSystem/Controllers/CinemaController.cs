using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 4: Cinema and Hall Management
// PIC: Erica Wong Xiao Yun
// TODO: Cinema CRUD, Hall CRUD, Seat categories, Seat maintenance
//       (available / disabled), AJAX integration
// ============================================================================
[Authorize(Roles = Roles.Admin)]
public class CinemaController : Controller
{
    // GET: Cinema/Index
    public IActionResult Index()
    {
        return View("ComingSoon");
    }
}
