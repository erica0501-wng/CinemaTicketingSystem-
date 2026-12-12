using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

[Authorize(Roles = Roles.Member)]
[AutoValidateAntiforgeryToken]
public class BookingController(DB db, Helper hp, BookingPayments stripe, PaymentConfirmation confirmation, BookingMessages messages, ILogger<BookingController> logger) : Controller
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

        using var tx = db.Database.BeginTransaction(IsolationLevel.Serializable);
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

        // Replace my old holds and reclaim expired holds within the same transaction.
        db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == s.Id &&
            (h.MemberId == memberId || (seatIds.Contains(h.SeatId) && h.ExpiresAt <= now))));

        foreach (var id in seatIds)
        {
            db.SeatHolds.Add(new SeatHold
            {
                ShowtimeId = s.Id,
                SeatId = id,
                MemberId = memberId,
                ExpiresAt = s.StartTime < now.AddMinutes(HoldMinutes) ? s.StartTime : now.AddMinutes(HoldMinutes),
            });
        }

        try
        {
            db.SaveChanges();
            tx.Commit();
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

    [HttpPost]
    public async Task<IActionResult> Pay(int id)
    {
        if (stripe.SetupError is string setupError)
        {
            TempData["Info"] = setupError;
            return RedirectToAction(nameof(Checkout), new { id });
        }

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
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
                Tickets = vm.Lines.Select(line => new Ticket { SeatId = line.Seat.Id, Price = line.Price }).ToList()
            };

            db.Bookings.Add(booking);
            db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == id && h.MemberId == vm.MemberId));
            await db.SaveChangesAsync();

            var returnUrl = Url.ActionLink(nameof(Return), values: new { id = booking.Id }, protocol: "https")!;
            var session = await stripe.Start(booking, returnUrl);
            db.Payments.Add(new Payment
            {
                BookingId = booking.Id,
                SessionId = session.GetProperty("id").GetString(),
                Amount = booking.TotalAmount,
                ExpiresAt = vm.ExpiresAt
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            if (vm.ExpiresAt <= DateTime.Now)
                return RedirectToAction(nameof(Return), new { id = booking.Id });
            return Redirect(session.GetProperty("url").GetString()!);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            logger.LogWarning("Stripe rejected the configured Sandbox API key");
            TempData["Info"] = "Stripe rejected the Sandbox API key. Check the key in the project's User Secrets.";
        }
        catch (Exception ex) when (ex is HttpRequestException or DbUpdateException or TaskCanceledException
            or Microsoft.Data.SqlClient.SqlException)
        {
            logger.LogWarning(ex, "Could not start checkout for showtime {ShowtimeId}", id);
            TempData["Info"] = "Checkout could not start. Please try again while your seats are reserved.";
        }

        return RedirectToAction(nameof(Checkout), new { id });
    }

    public Task<IActionResult> Return(int id) => Reconcile(id, close: false);

    [HttpPost]
    public Task<IActionResult> Abandon(int id) => Reconcile(id, close: true);

    [HttpPost]
    public Task<IActionResult> ResumePayment(int id) => Reconcile(id, close: false, resume: true);

    private async Task<IActionResult> Reconcile(int id, bool close, bool resume = false)
    {
        var memberId = hp.GetUserId();
        var booking = await db.Bookings.AsNoTracking().Include(b => b.Payment)
            .SingleOrDefaultAsync(b => b.Id == id && b.MemberId == memberId);
        if (booking == null) return NotFound();

        if (booking.Status == BookingStatus.Pending && booking.Payment?.SessionId is string sessionId)
        {
            try
            {
                var expired = booking.Payment.ExpiresAt <= DateTime.Now;
                var session = close || expired ? await stripe.Close(sessionId) : await stripe.Get(sessionId);
                if (resume && !expired && session.GetProperty("status").GetString() == "open")
                {
                    if (booking.Payment.ExpiresAt is DateTime deadline && deadline > DateTime.Now &&
                        session.GetProperty("url").GetString() is string url && !string.IsNullOrEmpty(url))
                        return Redirect(url);

                    session = await stripe.Close(sessionId);
                }
                await confirmation.Update(session);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException
                or DbUpdateException or Microsoft.Data.SqlClient.SqlException)
            {
                logger.LogWarning(ex, "Could not reconcile Stripe checkout for booking {BookingId}", id);
                TempData["Info"] = "The payment status could not be refreshed. Please try again.";
            }
        }

        return RedirectToAction(nameof(Done), new { id });
    }

    public IActionResult Done(int id)
    {
        var memberId = hp.GetUserId();
        var booking = db.Bookings.AsNoTracking().Details().Include(b => b.Payment)
            .FirstOrDefault(b => b.Id == id && b.MemberId == memberId);
        return booking == null ? NotFound() : View(booking);
    }

    public IActionResult History()
    {
        var memberId = hp.GetUserId();
        return View(db.Bookings.AsNoTracking().Include(b => b.Showtime).ThenInclude(s => s.Movie)
            .Where(b => b.MemberId == memberId).OrderByDescending(b => b.Id).ToList());
    }

    [HttpPost]
    public IActionResult Cancel(int id)
    {
        var memberId = hp.GetUserId()!.Value;
        var booking = db.Bookings.AsNoTracking().Include(b => b.Member)
            .Include(b => b.Showtime).ThenInclude(showtime => showtime.Movie)
            .SingleOrDefault(b => b.Id == id && b.MemberId == memberId);
        if (booking == null) return NotFound();

        TempData["Info"] = db.CancelPaid(id, memberId) == 0
            ? "Only paid, unused bookings for upcoming showtimes can be cancelled."
            : messages.Cancelled(booking)
                ? "Booking cancelled. No refund was issued."
                : "Booking cancelled. No refund was issued. The cancellation email could not be sent.";
        return RedirectToAction(nameof(Done), new { id });
    }

    public IActionResult Qr(int id)
    {
        var memberId = hp.GetUserId();
        var code = db.Tickets.Where(t => t.Id == id && t.Booking.MemberId == memberId &&
            t.Booking.Status == BookingStatus.Paid).Select(t => t.QrCode).SingleOrDefault();
        Response.Headers.CacheControl = "no-store";
        return code is Guid qr ? File(BookingMessages.QrImage(qr), "image/png") : NotFound();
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

        if (s.Status != ShowtimeStatus.Scheduled || s.StartTime <= now ||
            holds.Any(h => !h.Seat.IsActive || h.Seat.HallId != s.HallId)) return null;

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
