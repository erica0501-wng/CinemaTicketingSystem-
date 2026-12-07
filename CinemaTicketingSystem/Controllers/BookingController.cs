using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 6 & 7: Ticket Booking and Payment, Admin Booking Maintenance
// PIC: Loong Qian Xing
// Member : Select showtime, interactive seat selection, real-time availability,
//          temporary seat reservation (SeatHold), price calculation,
//          Stripe payment, SMS + e-ticket email with QR, history, cancellation
// Admin  : Booking maintenance, AJAX search/sort/paging
//
// Flow:  /Movie/Seats/5  (select seats)  --POST Hold-->  SeatHold x N (10 min)
//        /Booking/Checkout/5  (summary + countdown)  --POST Pay-->  Booking (Paid) + Tickets
//        /Booking/Done/12  (confirmation)
// TODO (PIC): replace the demo payment in Pay() with Stripe Checkout.
// ============================================================================
[Authorize(Roles = Roles.Member)]
[AutoValidateAntiforgeryToken]
public class BookingController(DB db, Helper hp) : Controller
{
    public const int MaxSeats = 10;            // max tickets per booking
    public const int HoldMinutes = 10;         // seat reservation time during checkout

    // GET: Booking/Seat/5  -> seat selection is on the seat plan page
    [AllowAnonymous]
    public IActionResult Seat(int id) => Redirect($"/Movie/Seats/{id}");

    // POST: Booking/Hold  (reserve the selected seats for HoldMinutes)
    [HttpPost]
    public IActionResult Hold(int showtimeId, int[] seatIds)
    {
        var memberId = hp.GetUserId()!.Value;
        var now = DateTime.Now;
        seatIds = seatIds.Distinct().ToArray();

        var s = db.Showtimes.Include(x => x.Hall).FirstOrDefault(x => x.Id == showtimeId);
        if (s == null) return NotFound();

        string? error =
            s.Status != ShowtimeStatus.Scheduled || s.StartTime <= now ? "This showtime is no longer available for booking." :
            seatIds.Length == 0 ? "Please select at least 1 seat." :
            seatIds.Length > MaxSeats ? $"You can book at most {MaxSeats} seats at a time." :
            null;

        if (error == null)
        {
            // Seats must belong to this hall and be active
            var valid = db.Seats.Count(x => seatIds.Contains(x.Id) && x.HallId == s.HallId && x.IsActive);

            // Not booked (Pending / Paid) and not held by another member
            var taken = db.Tickets.Any(t => seatIds.Contains(t.SeatId) && t.Booking.ShowtimeId == s.Id &&
                                            t.Booking.Status != BookingStatus.Cancelled) ||
                        db.SeatHolds.Any(h => seatIds.Contains(h.SeatId) && h.ShowtimeId == s.Id &&
                                              h.ExpiresAt > now && h.MemberId != memberId);

            error = valid != seatIds.Length ? "Some seats are not available." :
                    taken ? "Sorry, some of the seats were just taken. Please choose again." :
                    null;
        }

        if (error != null)
        {
            TempData["Info"] = error;
            return Redirect($"/Movie/Seats/{showtimeId}");
        }

        // Replace: my old holds for this showtime + expired holds on these seats
        db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == s.Id &&
            (h.MemberId == memberId || (seatIds.Contains(h.SeatId) && h.ExpiresAt <= now))));

        foreach (var id in seatIds)
        {
            db.SeatHolds.Add(new SeatHold
            {
                ShowtimeId = s.Id,
                SeatId = id,
                MemberId = memberId,
                ExpiresAt = now.AddMinutes(HoldMinutes),
            });
        }

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException)
        {
            // Unique index (ShowtimeId, SeatId): someone held the seat at the same moment
            TempData["Info"] = "Sorry, some of the seats were just taken. Please choose again.";
            return Redirect($"/Movie/Seats/{showtimeId}");
        }

        return RedirectToAction("Checkout", new { id = s.Id });
    }

    // GET: Booking/Checkout/5  (my held seats for showtime 5)
    public IActionResult Checkout(int id)
    {
        var vm = BuildCheckout(id);
        if (vm == null)
        {
            TempData["Info"] = "Your seat reservation has expired. Please select your seats again.";
            return Redirect($"/Movie/Seats/{id}");
        }

        return View(vm);
    }

    // POST: Booking/Release/5  (change seats: give the held seats back)
    [HttpPost]
    public IActionResult Release(int id)
    {
        var memberId = hp.GetUserId()!.Value;
        db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == id && h.MemberId == memberId));
        db.SaveChanges();
        return Redirect($"/Movie/Seats/{id}");
    }

    // POST: Booking/Pay/5  (DEMO payment — creates a paid booking)
    [HttpPost]
    public IActionResult Pay(int id)
    {
        var vm = BuildCheckout(id);
        if (vm == null)
        {
            TempData["Info"] = "Your seat reservation has expired. Please select your seats again.";
            return Redirect($"/Movie/Seats/{id}");
        }

        var booking = new Booking
        {
            MemberId = vm.MemberId,
            ShowtimeId = id,
            TotalAmount = vm.Total,
            Status = BookingStatus.Paid,
            PaidAt = DateTime.Now,
        };

        foreach (var line in vm.Lines)
        {
            booking.Tickets.Add(new Ticket { SeatId = line.Seat.Id, Price = line.Price });
        }

        db.Bookings.Add(booking);
        db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == id && h.MemberId == vm.MemberId));
        db.SaveChanges();

        return RedirectToAction("Done", new { id = booking.Id });
    }

    // GET: Booking/Done/12  (confirmation of my booking)
    public IActionResult Done(int id)
    {
        var memberId = hp.GetUserId();
        var b = db.Bookings
                  .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                  .Include(b => b.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
                  .Include(b => b.Tickets).ThenInclude(t => t.Seat).ThenInclude(s => s.SeatCategory)
                  .FirstOrDefault(b => b.Id == id && b.MemberId == memberId);

        if (b == null) return NotFound();
        return View(b);
    }

    // GET: Booking/History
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

    // ------------------------------------------------------------------------
    // My (not expired) held seats for a showtime, with prices. null = nothing held.
    private CheckoutVM? BuildCheckout(int showtimeId)
    {
        var memberId = hp.GetUserId()!.Value;
        var now = DateTime.Now;

        var holds = db.SeatHolds
                      .Include(h => h.Seat).ThenInclude(s => s.SeatCategory)
                      .Where(h => h.ShowtimeId == showtimeId && h.MemberId == memberId && h.ExpiresAt > now)
                      .OrderBy(h => h.Seat.Row).ThenBy(h => h.Seat.Number)
                      .ToList();

        if (holds.Count == 0) return null;

        var s = db.Showtimes
                  .Include(x => x.Movie)
                  .Include(x => x.Hall).ThenInclude(h => h.Cinema)
                  .First(x => x.Id == showtimeId);

        var prices = db.ShowtimePrices.Where(p => p.ShowtimeId == showtimeId)
                                      .ToDictionary(p => p.SeatCategoryId, p => p.Price);

        return new CheckoutVM
        {
            MemberId = memberId,
            Showtime = s,
            ExpiresAt = holds.Min(h => h.ExpiresAt),
            Lines = holds.Select(h => new CheckoutLine
            {
                Seat = h.Seat,
                Price = prices.TryGetValue(h.Seat.SeatCategoryId, out var p) ? p : h.Seat.SeatCategory.DefaultPrice,
            }).ToList(),
        };
    }
}

// Checkout page (PIC: Loong Qian Xing)
public class CheckoutVM
{
    public int MemberId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
    public List<CheckoutLine> Lines { get; set; } = [];
    public decimal Total => Lines.Sum(l => l.Price);
}

public class CheckoutLine
{
    public Seat Seat { get; set; } = null!;
    public decimal Price { get; set; }
}
