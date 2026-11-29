using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 7: Report Management
// PIC: Loong Qian Xing
// TODO: Ticket verification via QR code, sales reports & charts,
//       grossing report, top selling movies, customer report
// ============================================================================
[Authorize(Roles = Roles.Admin)]
public class ReportController : Controller
{
    // GET: Report/Index
    public IActionResult Index()
    {
        return View("ComingSoon");
    }

    // GET: Report/Verify  (scan QR to verify ticket)
    public IActionResult Verify()
    {
        return View("ComingSoon");
    }
}
