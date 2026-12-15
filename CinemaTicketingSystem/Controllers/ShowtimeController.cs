using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Mail;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 5: Showtime Management
// PIC: Erica Wong Xiao Yun
// - Showtime CRUD (AJAX search / filter / sort / paging)
// - Assign movie to cinema hall, date & time selection, live clash checking
// - Ticket pricing by seat category
// - Status: Scheduled -> Cancelled / Completed (auto-complete after end time)
// - Email notification (e-receipt) to affected members
//   when a showtime is cancelled or rescheduled; resend e-receipt
// ============================================================================
[Authorize(Roles = Roles.Admin)]
[AutoValidateAntiforgeryToken]
public class ShowtimeController(DB db, Helper hp, IWebHostEnvironment en) : Controller
{
    private const int PageSize = 10;
    private const int CleaningMinutes = 15;   // gap between two showtimes in the same hall
    private const int MinLeadMinutes = 30;    // new showtime must start at least 30 min from now

    // ========================================================================
    // List
    // ========================================================================

    // GET: Showtime  (AJAX search / filter / sort / paging)
    public IActionResult Index(string? search, int? cinema, string? status, DateOnly? date,
                               string? sort, string? dir, int page = 1)
    {
        AutoComplete();

        search = search?.Trim() ?? "";
        sort = sort is "movie" or "hall" or "sold" or "status" ? sort : "start";
        dir = dir == "desc" ? "desc" : "asc";

        var q = db.Showtimes
                  .Include(s => s.Movie)
                  .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                  .AsQueryable();

        if (search != "")
        {
            q = q.Where(s => s.Movie.Title.Contains(search) ||
                             s.Hall.Name.Contains(search) ||
                             s.Hall.Cinema.Name.Contains(search));
        }

        if (cinema != null) q = q.Where(s => s.Hall.CinemaId == cinema);
        // "Scheduled" = not started yet (bookable, same as member side); "Now Playing" = started, not ended
        var now = DateTime.Now;
        q = status switch
        {
            ShowtimeStatus.Scheduled  => q.Where(s => s.Status == ShowtimeStatus.Scheduled && s.StartTime > now),
            ShowtimeStatus.NowPlaying => q.Where(s => s.Status == ShowtimeStatus.Scheduled && s.StartTime <= now),
            ShowtimeStatus.Cancelled or ShowtimeStatus.Completed => q.Where(s => s.Status == status),
            _ => q,
        };

        if (date is DateOnly d)
        {
            var start = d.ToDateTime(TimeOnly.MinValue);
            var end = start.AddDays(1);
            q = q.Where(s => s.StartTime >= start && s.StartTime < end);
        }

        q = (sort, dir) switch
        {
            ("movie", "asc")   => q.OrderBy(s => s.Movie.Title).ThenBy(s => s.StartTime),
            ("movie", "desc")  => q.OrderByDescending(s => s.Movie.Title).ThenBy(s => s.StartTime),
            ("hall", "asc")    => q.OrderBy(s => s.Hall.Cinema.Name).ThenBy(s => s.Hall.Name).ThenBy(s => s.StartTime),
            ("hall", "desc")   => q.OrderByDescending(s => s.Hall.Cinema.Name).ThenByDescending(s => s.Hall.Name).ThenBy(s => s.StartTime),
            // Sold = tickets of bookings that are not cancelled (same as the "Sold" column)
            ("sold", "asc")    => q.OrderBy(s => s.Bookings.Where(b => b.Status != BookingStatus.Cancelled).SelectMany(b => b.Tickets).Count()).ThenBy(s => s.StartTime),
            ("sold", "desc")   => q.OrderByDescending(s => s.Bookings.Where(b => b.Status != BookingStatus.Cancelled).SelectMany(b => b.Tickets).Count()).ThenBy(s => s.StartTime),
            ("status", "asc")  => q.OrderBy(s => s.Status).ThenBy(s => s.StartTime),
            ("status", "desc") => q.OrderByDescending(s => s.Status).ThenBy(s => s.StartTime),
            (_, "desc")        => q.OrderByDescending(s => s.StartTime),
            _                  => q.OrderBy(s => s.StartTime),
        };

        var model = PagedList<Showtime>.Create(q, page, PageSize);

        // Tickets sold / seats per showtime (current page only)
        var ids = model.Items.Select(s => s.Id).ToList();
        var hallIds = model.Items.Select(s => s.HallId).Distinct().ToList();

        ViewBag.Sold = db.Tickets
                         .Where(t => ids.Contains(t.Booking.ShowtimeId) && t.Booking.Status != BookingStatus.Cancelled)
                         .GroupBy(t => t.Booking.ShowtimeId)
                         .Select(g => new { g.Key, Count = g.Count() })
                         .ToDictionary(x => x.Key, x => x.Count);

        ViewBag.Capacity = db.Seats
                             .Where(s => hallIds.Contains(s.HallId) && s.IsActive)
                             .GroupBy(s => s.HallId)
                             .Select(g => new { g.Key, Count = g.Count() })
                             .ToDictionary(x => x.Key, x => x.Count);

        ViewBag.Search = search;
        ViewBag.Cinema = cinema;
        ViewBag.Status = status;
        ViewBag.Date = date;
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
        {
            return PartialView("_Index", model);
        }

        ViewBag.Cinemas = db.Cinemas.OrderBy(c => c.Name).ToList();
        return View(model);
    }

    // ========================================================================
    // Detail
    // ========================================================================

    // GET: Showtime/Detail/1
    public IActionResult Detail(int id)
    {
        AutoComplete();

        var s = db.Showtimes
                  .Include(s => s.Movie)
                  .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                  .Include(s => s.Prices).ThenInclude(p => p.SeatCategory)
                  .FirstOrDefault(s => s.Id == id);

        if (s == null) return NotFound();

        ViewBag.SeatMap = SeatMapVM.Build(db, s);
        ViewBag.Bookings = db.Bookings
                             .Include(b => b.Member)
                             .Include(b => b.Tickets).ThenInclude(t => t.Seat)
                             .Where(b => b.ShowtimeId == id)
                             .OrderByDescending(b => b.BookingTime)
                             .ToList();

        return View(s);
    }

    // ========================================================================
    // Create / Edit
    // ========================================================================

    // GET: Showtime/Create?movieId=1&hallId=2
    public IActionResult Create(int? movieId, int? hallId)
    {
        var hall = hallId == null ? null : db.Halls.Find(hallId);

        var vm = new ShowtimeVM
        {
            MovieId = movieId,
            CinemaId = hall?.CinemaId,
            HallId = hall?.Id,
            Date = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
            Time = new TimeOnly(14, 0),
        };

        PrepareForm(vm, null);
        return View("Form", vm);
    }

    // POST: Showtime/Create
    [HttpPost]
    public IActionResult Create(ShowtimeVM vm)
    {
        var (movie, hall) = ValidateShowtime(vm, null);

        if (!ModelState.IsValid)
        {
            PrepareForm(vm, null);
            return View("Form", vm);
        }

        var start = vm.Date!.Value.ToDateTime(vm.Time!.Value);

        var s = new Showtime
        {
            MovieId = movie!.Id,
            HallId = hall!.Id,
            StartTime = start,
            EndTime = start.AddMinutes(movie.DurationMinutes),
            Status = ShowtimeStatus.Scheduled,
        };

        foreach (var p in vm.Prices)
        {
            s.Prices.Add(new ShowtimePrice { SeatCategoryId = p.SeatCategoryId, Price = p.Price!.Value });
        }

        db.Showtimes.Add(s);
        db.SaveChanges();

        TempData["Info"] = $"Showtime for \"{movie.Title}\" on {start:dd MMM yyyy, h:mm tt} created.";
        return RedirectToAction("Detail", new { id = s.Id });
    }

    // GET: Showtime/Edit/1
    public IActionResult Edit(int id)
    {
        var s = db.Showtimes.Include(s => s.Hall).Include(s => s.Prices).FirstOrDefault(s => s.Id == id);
        if (s == null) return NotFound();

        if (s.Status != ShowtimeStatus.Scheduled)
        {
            TempData["Info"] = $"A {s.Status.ToLower()} showtime cannot be edited.";
            return RedirectToAction("Detail", new { id });
        }

        var vm = new ShowtimeVM
        {
            Id = s.Id,
            MovieId = s.MovieId,
            CinemaId = s.Hall.CinemaId,
            HallId = s.HallId,
            Date = DateOnly.FromDateTime(s.StartTime),
            Time = TimeOnly.FromDateTime(s.StartTime),
            Prices = s.Prices.Select(p => new ShowtimePriceVM { SeatCategoryId = p.SeatCategoryId, Price = p.Price }).ToList(),
        };

        PrepareForm(vm, s);
        return View("Form", vm);
    }

    // POST: Showtime/Edit/1
    [HttpPost]
    public IActionResult Edit(ShowtimeVM vm)
    {
        var s = db.Showtimes
                  .Include(s => s.Movie)
                  .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                  .Include(s => s.Prices)
                  .FirstOrDefault(s => s.Id == vm.Id);

        if (s == null) return NotFound();

        if (s.Status != ShowtimeStatus.Scheduled)
        {
            TempData["Info"] = $"A {s.Status.ToLower()} showtime cannot be edited.";
            return RedirectToAction("Detail", new { id = s.Id });
        }

        var (movie, hall) = ValidateShowtime(vm, s);

        if (!ModelState.IsValid)
        {
            PrepareForm(vm, s);
            return View("Form", vm);
        }

        var oldStart = s.StartTime;
        var start = vm.Date!.Value.ToDateTime(vm.Time!.Value);

        s.MovieId = movie!.Id;
        s.Movie = movie;
        s.HallId = hall!.Id;
        s.Hall = hall;
        s.StartTime = start;
        s.EndTime = start.AddMinutes(movie.DurationMinutes);

        // Prices (affect new bookings only — existing tickets keep their price)
        foreach (var p in vm.Prices)
        {
            var price = s.Prices.FirstOrDefault(x => x.SeatCategoryId == p.SeatCategoryId);
            if (price == null)
            {
                s.Prices.Add(new ShowtimePrice { SeatCategoryId = p.SeatCategoryId, Price = p.Price!.Value });
            }
            else
            {
                price.Price = p.Price!.Value;
            }
        }

        db.SaveChanges();

        var info = $"Showtime #{s.Id} has been updated.";

        // Time changed -> notify members who already booked
        if (oldStart != start)
        {
            info = $"Showtime #{s.Id} has been rescheduled to {start:ddd, dd MMM yyyy, h:mm tt}.";

            var bookings = ActiveBookings(s.Id);
            info += bookings.Count > 0
                ? " " + Notify(s, bookings, cancelled: false, oldStart)
                : " No members have booked this showtime, so no email was sent.";
        }

        TempData["Info"] = info;
        return RedirectToAction("Detail", new { id = s.Id });
    }

    // ========================================================================
    // Status / Delete
    // ========================================================================

    // POST: Showtime/Cancel/1
    // Cancels the showtime + all its bookings, then emails the members.
    [HttpPost]
    public IActionResult Cancel(int id)
    {
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        var s = db.Showtimes
                  .Include(s => s.Movie)
                  .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                  .FirstOrDefault(s => s.Id == id);

        if (s == null) return NotFound();

        if (s.Status != ShowtimeStatus.Scheduled || s.StartTime <= DateTime.Now)
        {
            TempData["Info"] = "Only upcoming scheduled showtimes can be cancelled.";
            return RedirectToAction("Detail", new { id });
        }

        if (db.Payments.Any(p => p.Booking.ShowtimeId == id && p.Status == BookingStatus.Pending))
        {
            TempData["Info"] = "Wait for the pending checkout to complete or expire before cancelling this showtime.";
            return RedirectToAction("Detail", new { id });
        }

        var bookings = ActiveBookings(id);
        var now = DateTime.Now;

        s.Status = ShowtimeStatus.Cancelled;

        foreach (var b in bookings)
        {
            b.Status = BookingStatus.Cancelled;
            b.CancelledAt = now;
        }

        db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == id));
        db.SaveChanges();

        transaction.Commit();

        var info = $"Showtime #{s.Id} has been cancelled.";
        info += bookings.Count switch
        {
            0 => " There were no bookings to cancel.",
            1 => " 1 booking was also cancelled. " + Notify(s, bookings, cancelled: true),
            _ => $" {bookings.Count} bookings were also cancelled. " + Notify(s, bookings, cancelled: true),
        };

        TempData["Info"] = info;
        return RedirectToAction("Detail", new { id });
    }

    // POST: Showtime/Complete/1
    [HttpPost]
    public IActionResult Complete(int id)
    {
        var s = db.Showtimes.Find(id);
        if (s == null) return NotFound();

        if (s.Status != ShowtimeStatus.Scheduled || s.EndTime > DateTime.Now)
        {
            TempData["Info"] = "Only a scheduled showtime that has ended can be marked as completed.";
        }
        else
        {
            s.Status = ShowtimeStatus.Completed;
            db.SaveChanges();
            TempData["Info"] = $"Showtime #{s.Id} marked as completed.";
        }

        return RedirectToAction("Detail", new { id });
    }

    // POST: Showtime/Delete/1
    [HttpPost]
    public IActionResult Delete(int id)
    {
        var s = db.Showtimes.Find(id);
        if (s == null) return NotFound();

        if (db.Bookings.Any(b => b.ShowtimeId == id))
        {
            TempData["Info"] = $"Showtime #{id} has booking records and cannot be deleted. Cancel it instead.";
            return RedirectToAction("Detail", new { id });
        }

        db.Showtimes.Remove(s);   // prices & seat holds deleted by cascade
        db.SaveChanges();

        TempData["Info"] = $"Showtime #{id} deleted.";
        return RedirectToAction("Index");
    }

    // POST: Showtime/SendReceipt/5  (resend e-receipt of booking 5)
    [HttpPost]
    public IActionResult SendReceipt(int id)
    {
        var b = LoadBookings(db.Bookings.Where(b => b.Id == id)).FirstOrDefault();
        if (b == null) return NotFound();

        if (b.Status != BookingStatus.Paid)
        {
            TempData["Info"] = "E-receipt is only available for paid bookings.";
        }
        else
        {
            var intro = "<p>Thank you for booking with CineHub! Here is your e-receipt. " +
                        "Please show your e-ticket at the hall entrance.</p>";

            TempData["Info"] = TrySend(() => EmailReceipt(b, $"CineHub - E-Receipt for Booking #{b.Id}", intro, "E-RECEIPT"), out var err)
                ? $"The e-receipt has been emailed to {b.Member.Email}."
                : $"The e-receipt could not be emailed to {b.Member.Email}. Please try again later.";

            if (err != null) DevInfo(err);
        }

        return RedirectToAction("Detail", new { id = b.ShowtimeId });
    }

    // ========================================================================
    // AJAX
    // ========================================================================

    // GET: Showtime/Halls?cinemaId=1  -> [{ id, name }]
    public IActionResult Halls(int cinemaId)
    {
        var list = db.Halls
                     .Where(h => h.CinemaId == cinemaId)
                     .OrderBy(h => h.Name)
                     .Select(h => new { h.Id, h.Name })
                     .ToList();

        return Json(list);
    }

    // GET: Showtime/CheckClash?hallId=1&movieId=2&date=2026-12-05&time=14:00&id=0
    // -> { ok, message }  (live hall availability check on the form)
    public IActionResult CheckClash(int? id, int? hallId, int? movieId, DateOnly? date, TimeOnly? time)
    {
        var movie = movieId == null ? null : db.Movies.Find(movieId);

        if (movie == null || hallId == null || date == null || time == null)
        {
            return Json(new { ok = false, message = "" });
        }

        var start = date.Value.ToDateTime(time.Value);
        var end = start.AddMinutes(movie.DurationMinutes);
        var clash = FindClash(hallId.Value, start, end, id);

        return clash == null
            ? Json(new { ok = true, message = $"Hall is available. Ends at {end:h:mm tt} ({movie.DurationMinutes} min)." })
            : Json(new { ok = false, message = ClashMessage(clash) });
    }

    // ========================================================================
    // Private helpers
    // ========================================================================

    // Scheduled showtimes that have ended -> Completed
    private void AutoComplete()
    {
        var now = DateTime.Now;
        db.Showtimes
          .Where(s => s.Status == ShowtimeStatus.Scheduled && s.EndTime < now)
          .ExecuteUpdate(s => s.SetProperty(x => x.Status, ShowtimeStatus.Completed));
    }

    // Validation that needs the database. Returns the selected movie & hall.
    private (Movie?, Hall?) ValidateShowtime(ShowtimeVM vm, Showtime? existing)
    {
        var movie = vm.MovieId == null ? null : db.Movies.Find(vm.MovieId);
        var hall = vm.HallId == null ? null : db.Halls.Find(vm.HallId);
        bool hasBookings = existing != null && db.Bookings.Any(b => b.ShowtimeId == existing.Id);

        // Movie
        if (vm.MovieId != null && movie == null)
        {
            ModelState.AddModelError("MovieId", "Movie not found.");
        }
        else if (movie != null && movie.Status == MovieStatus.Ended && existing?.MovieId != movie.Id)
        {
            ModelState.AddModelError("MovieId", "This movie has ended and cannot be scheduled.");
        }

        // Hall must belong to the selected cinema
        if (vm.HallId != null && (hall == null || hall.CinemaId != vm.CinemaId))
        {
            ModelState.AddModelError("HallId", "Please select a hall of the selected cinema.");
        }

        // Tickets refer to seats of the hall -> hall / movie fixed once booked
        if (existing != null && hasBookings)
        {
            if (vm.HallId != existing.HallId)
                ModelState.AddModelError("HallId", "Hall cannot be changed because this showtime already has bookings.");
            if (vm.MovieId != existing.MovieId)
                ModelState.AddModelError("MovieId", "Movie cannot be changed because this showtime already has bookings.");
        }

        // Date & time
        if (vm.Date != null && vm.Time != null && IsValid("Date"))
        {
            var start = vm.Date.Value.ToDateTime(vm.Time.Value);
            bool timeChanged = existing == null || existing.StartTime != start;

            if (timeChanged && start < DateTime.Now.AddMinutes(MinLeadMinutes))
            {
                ModelState.AddModelError("Time", $"Showtime must start at least {MinLeadMinutes} minutes from now.");
            }

            if (movie != null && vm.Date < movie.ReleaseDate)
            {
                ModelState.AddModelError("Date", $"This movie is only released on {movie.ReleaseDate:dd MMM yyyy}.");
            }

            if (movie != null && hall != null)
            {
                var clash = FindClash(hall.Id, start, start.AddMinutes(movie.DurationMinutes), existing?.Id);
                if (clash != null) ModelState.AddModelError("Time", ClashMessage(clash));
            }
        }

        // Prices: exactly one price for every seat category
        var categoryIds = db.SeatCategories.Select(c => c.Id).ToList();
        if (vm.Prices.Count != categoryIds.Count ||
            vm.Prices.Select(p => p.SeatCategoryId).Distinct().Count() != categoryIds.Count ||
            vm.Prices.Any(p => !categoryIds.Contains(p.SeatCategoryId)))
        {
            ModelState.AddModelError("", "Please enter the ticket price for every seat category.");
        }

        return (movie, hall);
    }

    // Another (not cancelled) showtime in the same hall overlapping [start, end + cleaning time)
    private Showtime? FindClash(int hallId, DateTime start, DateTime end, int? exceptId)
    {
        var endWithCleaning = end.AddMinutes(CleaningMinutes);
        var startWithCleaning = start.AddMinutes(-CleaningMinutes);

        return db.Showtimes
                 .Include(s => s.Movie)
                 .Where(s => s.HallId == hallId &&
                             s.Id != exceptId &&
                             s.Status != ShowtimeStatus.Cancelled &&
                             s.StartTime < endWithCleaning &&
                             s.EndTime > startWithCleaning)
                 .OrderBy(s => s.StartTime)
                 .FirstOrDefault();
    }

    private static string ClashMessage(Showtime clash)
    {
        return $"Hall is not available: \"{clash.Movie.Title}\" is showing " +
               $"{clash.StartTime:h:mm tt} - {clash.EndTime:h:mm tt} (+{CleaningMinutes} min cleaning).";
    }

    // Dropdown lists + price rows for the form
    private void PrepareForm(ShowtimeVM vm, Showtime? existing)
    {
        var categories = db.SeatCategories.OrderBy(c => c.DefaultPrice).ToList();

        // Keep posted prices, fill missing ones with the default price
        vm.Prices = categories.Select(c =>
        {
            var posted = vm.Prices.FirstOrDefault(p => p.SeatCategoryId == c.Id);
            return new ShowtimePriceVM
            {
                SeatCategoryId = c.Id,
                Name = c.Name,
                Color = c.Color,
                Price = posted == null ? c.DefaultPrice : posted.Price,
            };
        }).ToList();

        vm.HasBookings = existing != null && db.Bookings.Any(b => b.ShowtimeId == existing.Id);

        ViewBag.Movies = db.Movies
                           .Where(m => m.Status != MovieStatus.Ended || m.Id == vm.MovieId)
                           .OrderBy(m => m.Title)
                           .ToList();

        ViewBag.Cinemas = db.Cinemas.OrderBy(c => c.Name).ToList();
        ViewBag.Halls = db.Halls.Where(h => h.CinemaId == vm.CinemaId).OrderBy(h => h.Name).ToList();
        ViewBag.Status = existing?.Status;
    }

    private List<Booking> ActiveBookings(int showtimeId)
    {
        return LoadBookings(db.Bookings.Where(b => b.ShowtimeId == showtimeId && b.Status != BookingStatus.Cancelled))
               .ToList();
    }

    private static IQueryable<Booking> LoadBookings(IQueryable<Booking> q)
    {
        return q.Include(b => b.Member)
                .Include(b => b.Tickets).ThenInclude(t => t.Seat)
                .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                .Include(b => b.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema);
    }

    // ------------------------------------------------------------------------
    // Notification (Email e-receipt)
    // ------------------------------------------------------------------------

    // Email every affected member. Returns a summary for the flash message.
    private string Notify(Showtime s, List<Booking> bookings, bool cancelled, DateTime? oldStart = null)
    {
        int emailSent = 0;
        string? error = null;

        foreach (var b in bookings)
        {
            string subject, intro, title;

            if (cancelled)
            {
                title = "CANCELLATION RECEIPT";
                subject = $"CineHub - Showtime Cancelled (Booking #{b.Id})";
                intro = $"""
                    <p>We are sorry to inform you that the showtime below has been
                    <b style="color:#dc3545">cancelled</b>. Your booking has been cancelled
                    {(b.PaidAt != null ? $"and a full refund of <b>RM {b.TotalAmount:N2}</b> will be returned to your original payment method within 7 working days" : "and no payment was charged")}.</p>
                    """;
            }
            else
            {
                title = "UPDATED E-RECEIPT";
                subject = $"CineHub - Showtime Rescheduled (Booking #{b.Id})";
                intro = $"""
                    <p>Please note that the showtime below has been <b>rescheduled</b> from
                    <s>{oldStart:dddd, dd MMM yyyy, h:mm tt}</s> to
                    <b style="color:#198754">{s.StartTime:dddd, dd MMM yyyy, h:mm tt}</b>.
                    Your seats remain the same. Here is your updated e-receipt.</p>
                    """;
            }

            if (TrySend(() => EmailReceipt(b, subject, intro, title), out var e1)) emailSent++;
            else error = e1;
        }

        if (error != null) DevInfo(error);

        int failed = bookings.Count - emailSent;
        return failed == 0
            ? $"An email notification has been sent to {Members(emailSent)}."
            : emailSent == 0
                ? $"The email notification could not be sent to {Members(failed)}."
                : $"An email notification has been sent to {Members(emailSent)}, but could not be sent to {Members(failed)}.";

        static string Members(int n) => n == 1 ? "1 member" : $"{n} members";
    }

    // Dispose the mail afterwards so the attached poster file is released
    private void EmailReceipt(Booking b, string subject, string intro, string title)
    {
        using var mail = ReceiptMail(b, subject, intro, title);
        hp.SendEmail(mail);
    }

    // HTML e-receipt (movie poster embedded as inline image)
    private MailMessage ReceiptMail(Booking b, string subject, string intro, string title)
    {
        var s = b.Showtime;
        var mail = new MailMessage();
        mail.To.Add(new MailAddress(b.Member.Email, b.Member.Name));
        mail.Subject = subject;
        mail.IsBodyHtml = true;

        var posterHtml = "";
        if (!string.IsNullOrEmpty(s.Movie.PosterURL))
        {
            var path = Path.Combine(en.WebRootPath, "posters", s.Movie.PosterURL);
            if (System.IO.File.Exists(path))
            {
                var att = new Attachment(path) { ContentId = "poster" };
                mail.Attachments.Add(att);
                posterHtml = """<img src="cid:poster" width="100" style="border-radius:6px;float:right;margin-left:12px">""";
            }
        }

        var seats = string.Join(", ", b.Tickets.OrderBy(t => t.Seat.Row).ThenBy(t => t.Seat.Number).Select(t => t.Seat.Code));
        var rows = string.Join("", b.Tickets.OrderBy(t => t.Seat.Row).ThenBy(t => t.Seat.Number).Select(t =>
            $"""<tr><td style="padding:4px 8px;border-bottom:1px solid #eee">Seat {t.Seat.Code}</td><td style="padding:4px 8px;border-bottom:1px solid #eee;text-align:right">RM {t.Price:N2}</td></tr>"""));

        string H(string v) => WebUtility.HtmlEncode(v);

        mail.Body = $"""
            <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto;border:1px solid #ddd;border-radius:8px;overflow:hidden">
                <div style="background:#212529;color:#fff;padding:16px 24px;font-size:20px;font-weight:bold">
                    🎬 CineHub <span style="float:right;font-size:13px;font-weight:normal;padding-top:5px">{title}</span>
                </div>
                <div style="padding:24px">
                    <p>Dear {H(b.Member.Name)},</p>
                    {intro}
                    <div style="background:#f8f9fa;border-radius:6px;padding:16px;overflow:hidden">
                        {posterHtml}
                        <div style="font-size:18px;font-weight:bold;margin-bottom:8px">{H(s.Movie.Title)} ({H(s.Movie.Classification)})</div>
                        <div><b>Cinema:</b> {H(s.Hall.Cinema.Name)}, {H(s.Hall.Name)}</div>
                        <div><b>Date &amp; Time:</b> {s.StartTime:dddd, dd MMM yyyy, h:mm tt}</div>
                        <div><b>Seats:</b> {seats}</div>
                    </div>
                    <table style="width:100%;border-collapse:collapse;margin-top:16px;font-size:14px">
                        <tr><td style="padding:4px 8px">Booking No.</td><td style="padding:4px 8px;text-align:right"><b>#{b.Id}</b></td></tr>
                        <tr><td style="padding:4px 8px">Booking Date</td><td style="padding:4px 8px;text-align:right">{b.BookingTime:dd MMM yyyy, h:mm tt}</td></tr>
                        <tr><td style="padding:4px 8px">Payment</td><td style="padding:4px 8px;text-align:right">{(b.PaidAt != null ? $"Paid on {b.PaidAt:dd MMM yyyy}" : "Not paid")}</td></tr>
                        <tr><td style="padding:4px 8px">Status</td><td style="padding:4px 8px;text-align:right">{b.Status}</td></tr>
                        {rows}
                        <tr><td style="padding:8px;font-weight:bold">TOTAL</td><td style="padding:8px;text-align:right;font-weight:bold;font-size:16px">RM {b.TotalAmount:N2}</td></tr>
                    </table>
                    <p>Regards,<br>CineHub Cinema</p>
                </div>
                <div style="background:#f1f1f1;color:#777;padding:12px 24px;font-size:12px">
                    Sent on {DateTime.Now:dddd, dd MMMM yyyy, h:mm tt}. This is an automated email, please do not reply.
                </div>
            </div>
            """;

        return mail;
    }

    private static bool TrySend(Action send, out string? error)
    {
        try
        {
            send();
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    // Development only: show why the email failed (see _Layout.cshtml)
    private void DevInfo(string error)
    {
        if (en.IsDevelopment())
        {
            TempData["DevInfo"] = $"Email could not be sent: {error} Please check the Smtp settings in User Secrets (see README).";
        }
    }

    private bool IsValid(string key)
    {
        return ModelState.GetFieldValidationState(key) == ModelValidationState.Valid;
    }
}
