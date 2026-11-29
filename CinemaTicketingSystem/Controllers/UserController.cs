using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 2: Admin & Member Maintenance
// PIC: Yong Qiyuan
// TODO: Admin CRUD, Member CRUD, AJAX search/sort/paging, Block/Unblock
// ============================================================================
[Authorize(Roles = Roles.Admin)]
public class UserController : Controller
{
    // GET: User/Admins
    public IActionResult Admins()
    {
        return View("ComingSoon");
    }

    // GET: User/Members
    public IActionResult Members()
    {
        return View("ComingSoon");
    }
}
