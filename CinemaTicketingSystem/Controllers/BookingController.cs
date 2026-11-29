using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 6 & 7: Ticket Booking and Payment, Admin Booking Maintenance
// PIC: Loong Qian Xing
// Member : Select showtime, interactive seat selection, real-time availability,
//          temporary seat reservation (SeatHold), price calculation,
//          Stripe payment, SMS + e-ticket email with QR, history, cancellation
// Admin  : Booking maintenance, AJAX search/sort/paging
// ============================================================================
public class BookingController : Controller
{
    // GET: Booking/Seat/5  (seat selection for showtime 5)
    [Authorize(Roles = Roles.Member)]
    public IActionResult Seat(int id)
    {
        return View("ComingSoon");
    }

    // GET: Booking/History
    [Authorize(Roles = Roles.Member)]
    public IActionResult History()
    {
        return View("ComingSoon");
    }

    // GET: Booking/Manage
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Manage()
    {
        return View("ComingSoon");
    }
}
