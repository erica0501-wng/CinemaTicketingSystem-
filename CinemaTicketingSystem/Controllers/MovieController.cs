using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 3: Movie Management
// PIC: Erica Wong Xiao Yun
// Public : Movie listing & detail, filtering (genre / rating / status),
//          AJAX search / sort / paging, available cinemas & showtimes,
//          seat availability
// Admin  : Movie CRUD, poster upload + crop / resize / rotate / flip,
//          webcam capture, multiple photos with drag-and-drop upload
// ============================================================================
[AutoValidateAntiforgeryToken]
public class MovieController(DB db, Helper hp) : Controller
{
    private const int PublicPageSize = 8;
    private const int AdminPageSize = 10;
    private const int MaxPhotos = 10;         // photos per movie
    private const int MaxPhotoMB = 2;
    private const int ShowDays = 7;           // showtimes shown for the next 7 days

    private bool IsAjax => Request.Headers.XRequestedWith == "XMLHttpRequest";

    // ========================================================================
    // PUBLIC
    // ========================================================================

    // GET: Movie  (listing — AJAX search / filter / sort / paging)
    //   genre / language / rating can be selected more than once:
    //   /Movie?genre=1&genre=3&language=English&rating=U
    public IActionResult Index(string? search, int[] genre, string[] language, string[] rating,
                               string? status, string? sort, int page = 1)
    {
        search = search?.Trim() ?? "";
        sort = sort is "title" or "duration" or "oldest" ? sort : "latest";
        rating = rating.Where(MovieRating.All.Contains).ToArray();

        var q = db.Movies.Include(m => m.Genre).AsQueryable();

        // Search
        if (search != "")
        {
            q = q.Where(m => m.Title.Contains(search) ||
                             m.Language.Contains(search) ||
                             m.Genre.Name.Contains(search));
        }

        // Filters (genre, language, rating, status). Default status: hide ended movies.
        if (genre.Length > 0)
        {
            q = q.Where(m => genre.Contains(m.GenreId));
        }

        if (language.Length > 0)
        {
            q = q.Where(m => language.Contains(m.Language));
        }

        if (rating.Length > 0)
        {
            q = q.Where(m => rating.Contains(m.Classification));
        }

        if (status != null && MovieStatus.All.Contains(status))
        {
            q = q.Where(m => m.Status == status);
        }
        else
        {
            q = q.Where(m => m.Status != MovieStatus.Ended);
        }

        // Sort
        q = sort switch
        {
            "title"    => q.OrderBy(m => m.Title),
            "duration" => q.OrderBy(m => m.DurationMinutes),
            "oldest"   => q.OrderBy(m => m.ReleaseDate),
            _          => q.OrderByDescending(m => m.ReleaseDate),
        };

        var model = PagedList<Movie>.Create(q, page, PublicPageSize);

        ViewBag.Search = search;
        ViewBag.Genre = genre;
        ViewBag.Language = language;
        ViewBag.Rating = rating;
        ViewBag.Status = status;
        ViewBag.Sort = sort;

        if (IsAjax) return PartialView("_Index", model);

        ViewBag.Genres = db.Genres.OrderBy(g => g.Name).ToList();
        ViewBag.Languages = db.Movies.Where(m => m.Status != MovieStatus.Ended)
                                     .Select(m => m.Language).Distinct().OrderBy(l => l).ToList();
        return View(model);
    }

    // GET: Movie/Detail/1
    public IActionResult Detail(int id)
    {
        var m = db.Movies
                  .Include(m => m.Genre)
                  .Include(m => m.Photos)
                  .FirstOrDefault(m => m.Id == id);

        if (m == null) return NotFound();

        var now = DateTime.Now;
        var to = DateTime.Today.AddDays(ShowDays);

        var q = db.Showtimes
                  .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                  .Where(s => s.MovieId == id &&
                              s.Status == ShowtimeStatus.Scheduled &&
                              s.StartTime > now && s.StartTime < to);

        // All cinemas are loaded; the "Regions" dropdown filters them (default = all)

        var showtimes = q.OrderBy(s => s.StartTime).ToList();

        ViewBag.Showtimes = showtimes;
        ViewBag.SeatsLeft = SeatsLeft(showtimes);

        ViewBag.Capacity = SeatCount.Capacity(db, showtimes);

        return View(m);
    }

    // GET: Movie/Seats/5  (seat availability of showtime 5 — auto refresh via AJAX)
    public IActionResult Seats(int id)
    {
        var s = db.Showtimes
                  .Include(s => s.Movie)
                  .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                  .FirstOrDefault(s => s.Id == id);

        if (s == null) return NotFound();

        // Member came back to choose again: give back their own held seats (see BookingController.Hold)
        if (!IsAjax && User.IsInRole(Roles.Member) && hp.GetUserId() is int memberId)
        {
            db.SeatHolds.RemoveRange(db.SeatHolds.Where(h => h.ShowtimeId == id && h.MemberId == memberId));
            db.SaveChanges();
        }

        var model = SeatMapVM.Build(db, s);

        if (IsAjax) return PartialView("_SeatPlan", model);

        // "Available Showtimes": same movie, same cinema, same day (still to come + this one)
        var day = s.StartTime.Date;
        var now = DateTime.Now;
        ViewBag.Others = db.Showtimes
                           .Include(x => x.Hall)
                           .Where(x => x.MovieId == s.MovieId &&
                                       x.Hall.CinemaId == s.Hall.CinemaId &&
                                       x.StartTime >= day && x.StartTime < day.AddDays(1) &&
                                       x.Status == ShowtimeStatus.Scheduled &&
                                       (x.StartTime > now || x.Id == s.Id))
                           .OrderBy(x => x.StartTime)
                           .ToList();

        ViewBag.Categories = db.SeatCategories.OrderBy(c => c.DefaultPrice).ToList();
        return View(model);
    }

    // ========================================================================
    // ADMIN — Movie Maintenance
    // ========================================================================

    // GET: Movie/Manage  (AJAX search / filter / sort / paging)
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Manage(string? search, int? genre, string? status, string? sort, string? dir, int page = 1)
    {
        search = search?.Trim() ?? "";
        sort = sort is "title" or "genre" or "rating" or "duration" or "release" or "status" or "sold" ? sort : "id";
        dir = dir == "desc" ? "desc" : "asc";

        var q = db.Movies.Include(m => m.Genre).AsQueryable();

        if (search != "")
        {
            q = q.Where(m => m.Title.Contains(search) || m.Language.Contains(search));
        }

        if (genre != null) q = q.Where(m => m.GenreId == genre);
        if (status != null && MovieStatus.All.Contains(status)) q = q.Where(m => m.Status == status);

        q = (sort, dir) switch
        {
            ("title", "asc")     => q.OrderBy(m => m.Title),
            ("title", "desc")    => q.OrderByDescending(m => m.Title),
            ("genre", "asc")     => q.OrderBy(m => m.Genre.Name),
            ("genre", "desc")    => q.OrderByDescending(m => m.Genre.Name),
            ("rating", "asc")    => q.OrderBy(m => m.Classification),
            ("rating", "desc")   => q.OrderByDescending(m => m.Classification),
            ("duration", "asc")  => q.OrderBy(m => m.DurationMinutes),
            ("duration", "desc") => q.OrderByDescending(m => m.DurationMinutes),
            ("release", "asc")   => q.OrderBy(m => m.ReleaseDate),
            ("release", "desc")  => q.OrderByDescending(m => m.ReleaseDate),
            ("status", "asc")    => q.OrderBy(m => m.Status),
            ("status", "desc")   => q.OrderByDescending(m => m.Status),
            // Tickets sold — same rule as the homepage "Top 6 Movies" ranking
            ("sold", "asc")      => q.OrderBy(m => m.Showtimes.SelectMany(s => s.Bookings)
                                                   .Where(b => b.Status != BookingStatus.Cancelled)
                                                   .SelectMany(b => b.Tickets).Count()).ThenBy(m => m.Title),
            ("sold", "desc")     => q.OrderByDescending(m => m.Showtimes.SelectMany(s => s.Bookings)
                                                   .Where(b => b.Status != BookingStatus.Cancelled)
                                                   .SelectMany(b => b.Tickets).Count()).ThenBy(m => m.Title),
            (_, "desc")          => q.OrderByDescending(m => m.Id),
            _                    => q.OrderBy(m => m.Id),
        };

        var model = PagedList<Movie>.Create(q, page, AdminPageSize);

        // Number of upcoming showtimes per movie (current page only)
        var ids = model.Items.Select(m => m.Id).ToList();
        var now = DateTime.Now;
        ViewBag.Upcoming = db.Showtimes
                             .Where(s => ids.Contains(s.MovieId) && s.Status == ShowtimeStatus.Scheduled && s.StartTime > now)
                             .GroupBy(s => s.MovieId)
                             .Select(g => new { g.Key, Count = g.Count() })
                             .ToDictionary(x => x.Key, x => x.Count);

        // Tickets sold per movie (bookings not cancelled) — same as the homepage ranking
        ViewBag.Sold = db.Tickets
                         .Where(t => ids.Contains(t.Booking.Showtime.MovieId) && t.Booking.Status != BookingStatus.Cancelled)
                         .GroupBy(t => t.Booking.Showtime.MovieId)
                         .Select(g => new { g.Key, Count = g.Count() })
                         .ToDictionary(x => x.Key, x => x.Count);

        ViewBag.Search = search;
        ViewBag.Genre = genre;
        ViewBag.Status = status;
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        if (IsAjax) return PartialView("_Manage", model);

        ViewBag.Genres = db.Genres.OrderBy(g => g.Name).ToList();
        return View(model);
    }

    // GET: Movie/CheckTitle  (used by [Remote] — true = title is available)
    [Authorize(Roles = Roles.Admin)]
    public IActionResult CheckTitle(string title, int id)
    {
        title = title?.Trim() ?? "";
        return Json(!db.Movies.Any(m => m.Title == title && m.Id != id));
    }

    // GET: Movie/Create
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create()
    {
        var vm = new MovieVM { ReleaseDate = DateOnly.FromDateTime(DateTime.Today).AddDays(14) };
        ViewBag.Genres = db.Genres.OrderBy(g => g.Name).ToList();
        return View("Form", vm);
    }

    // POST: Movie/Create
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create(MovieVM vm)
    {
        ValidateMovie(vm, null);

        if (!ModelState.IsValid)
        {
            ViewBag.Genres = db.Genres.OrderBy(g => g.Name).ToList();
            return View("Form", vm);
        }

        var m = new Movie();
        CopyToMovie(vm, m);

        if (vm.Poster != null)
        {
            m.PosterURL = hp.SavePhoto(vm.Poster, "posters", 400, 600);
        }

        foreach (var f in vm.Photos)
        {
            m.Photos.Add(new MoviePhoto { PhotoURL = hp.SavePhoto(f, "movie-photos", 960, 540) });
        }

        db.Movies.Add(m);
        db.SaveChanges();

        TempData["Info"] = $"Movie \"{m.Title}\" created with {m.Photos.Count} photo(s).";
        return RedirectToAction("Manage");
    }

    // GET: Movie/Edit/1
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Edit(int id)
    {
        var m = db.Movies.Include(m => m.Photos).FirstOrDefault(m => m.Id == id);
        if (m == null) return NotFound();

        var vm = new MovieVM
        {
            Id = m.Id,
            Title = m.Title,
            Description = m.Description,
            GenreId = m.GenreId,
            DurationMinutes = m.DurationMinutes,
            Classification = m.Classification,
            Language = m.Language,
            ReleaseDate = m.ReleaseDate,
            Status = m.Status,
            PosterURL = m.PosterURL,
            ExistingPhotos = m.Photos,
        };

        ViewBag.Genres = db.Genres.OrderBy(g => g.Name).ToList();
        return View("Form", vm);
    }

    // POST: Movie/Edit/1
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Edit(MovieVM vm)
    {
        var m = db.Movies.Include(m => m.Photos).FirstOrDefault(m => m.Id == vm.Id);
        if (m == null) return NotFound();

        ValidateMovie(vm, m);

        if (!ModelState.IsValid)
        {
            vm.PosterURL = m.PosterURL;
            vm.ExistingPhotos = m.Photos;
            ViewBag.Genres = db.Genres.OrderBy(g => g.Name).ToList();
            return View("Form", vm);
        }

        CopyToMovie(vm, m);

        if (vm.Poster != null)
        {
            hp.DeletePhoto(m.PosterURL, "posters");
            m.PosterURL = hp.SavePhoto(vm.Poster, "posters", 400, 600);
        }
        else if (vm.RemovePoster)
        {
            hp.DeletePhoto(m.PosterURL, "posters");
            m.PosterURL = null;
        }

        foreach (var f in vm.Photos)
        {
            m.Photos.Add(new MoviePhoto { PhotoURL = hp.SavePhoto(f, "movie-photos", 960, 540) });
        }

        db.SaveChanges();

        TempData["Info"] = $"Movie \"{m.Title}\" updated.";
        return RedirectToAction("Detail", new { id = m.Id });
    }

    // POST: Movie/Delete/1
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Delete(int id)
    {
        var m = db.Movies.Include(m => m.Photos).FirstOrDefault(m => m.Id == id);
        if (m == null) return NotFound();

        if (db.Bookings.Any(b => b.Showtime.MovieId == id))
        {
            TempData["Info"] = $"\"{m.Title}\" has bookings and cannot be deleted. Change its status to Ended instead.";
            return RedirectToAction("Manage");
        }

        hp.DeletePhoto(m.PosterURL, "posters");
        foreach (var p in m.Photos)
        {
            hp.DeletePhoto(p.PhotoURL, "movie-photos");
        }

        db.Movies.Remove(m);   // photos, showtimes & prices deleted by cascade
        db.SaveChanges();

        TempData["Info"] = $"Movie \"{m.Title}\" deleted.";
        return RedirectToAction("Manage");
    }

    // POST: Movie/DeletePhoto/3  (AJAX)
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult DeletePhoto(int id)
    {
        var p = db.MoviePhotos.Find(id);
        if (p == null) return NotFound();

        hp.DeletePhoto(p.PhotoURL, "movie-photos");
        db.MoviePhotos.Remove(p);
        db.SaveChanges();

        return Ok();
    }

    // ========================================================================
    // Private helpers
    // ========================================================================

    // Server-side validation that cannot be done with attributes alone
    private void ValidateMovie(MovieVM vm, Movie? existing)
    {
        vm.Title = vm.Title?.Trim() ?? "";
        var today = DateOnly.FromDateTime(DateTime.Today);
        var now = DateTime.Now;

        if (IsValid("Title") && db.Movies.Any(m => m.Title == vm.Title && m.Id != vm.Id))
        {
            ModelState.AddModelError("Title", "Movie title already exists.");
        }

        if (vm.GenreId != null && !db.Genres.Any(g => g.Id == vm.GenreId))
        {
            ModelState.AddModelError("GenreId", "Invalid genre.");
        }

        // Status must match the release date
        if (vm.ReleaseDate is DateOnly d && IsValid("Status"))
        {
            if (d.Year < 1900 || d > today.AddYears(2))
            {
                ModelState.AddModelError("ReleaseDate", "Release date must be between 1900 and 2 years from today.");
            }
            else if (vm.Status == MovieStatus.ComingSoon && d <= today)
            {
                ModelState.AddModelError("ReleaseDate", "A Coming Soon movie must have a future release date.");
            }
            else if (vm.Status != MovieStatus.ComingSoon && d > today)
            {
                ModelState.AddModelError("ReleaseDate", $"A movie that is {vm.Status} cannot have a future release date.");
            }
        }

        if (existing != null)
        {
            bool hasUpcoming = db.Showtimes.Any(s => s.MovieId == existing.Id &&
                                                     s.Status == ShowtimeStatus.Scheduled &&
                                                     s.StartTime > now);

            if (hasUpcoming && vm.Status == MovieStatus.Ended && existing.Status != MovieStatus.Ended)
            {
                ModelState.AddModelError("Status", "Cancel the upcoming showtimes before ending this movie.");
            }

            if (hasUpcoming && vm.DurationMinutes != null && vm.DurationMinutes != existing.DurationMinutes)
            {
                ModelState.AddModelError("DurationMinutes", "Duration cannot be changed because this movie has upcoming showtimes.");
            }
        }

        // Poster (already cropped & resized by the browser, resized again on server)
        if (vm.Poster != null)
        {
            var err = hp.ValidatePhoto(vm.Poster, MaxPhotoMB);
            if (err != "") ModelState.AddModelError("Poster", err);
        }

        // Multiple photos
        int existingCount = existing?.Photos.Count ?? 0;
        if (existingCount + vm.Photos.Count > MaxPhotos)
        {
            ModelState.AddModelError("Photos", $"A movie can have at most {MaxPhotos} photos (currently {existingCount}).");
        }

        foreach (var f in vm.Photos)
        {
            var err = hp.ValidatePhoto(f, MaxPhotoMB);
            if (err != "")
            {
                ModelState.AddModelError("Photos", $"{f.FileName}: {err}");
            }
        }
    }

    private bool IsValid(string key)
    {
        return ModelState.GetFieldValidationState(key) == ModelValidationState.Valid;
    }

    private static void CopyToMovie(MovieVM vm, Movie m)
    {
        m.Title = vm.Title.Trim();
        m.Description = vm.Description.Trim();
        m.GenreId = vm.GenreId!.Value;
        m.DurationMinutes = vm.DurationMinutes!.Value;
        m.Classification = vm.Classification;
        m.Language = vm.Language.Trim();
        m.ReleaseDate = vm.ReleaseDate!.Value;
        m.Status = vm.Status;
    }

    // Showtime id -> number of seats still available
    private Dictionary<int, int> SeatsLeft(List<Showtime> showtimes) => SeatCount.Left(db, showtimes);
}
