using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 4: Cinema and Hall Management
// PIC: Erica Wong Xiao Yun
// - Cinema location CRUD (AJAX search / filter / sort / paging)
// - Hall CRUD (seat layout generated automatically)
// - Seat categories (Standard, Premium, Couple ...) CRUD
// - Seat maintenance: interactive seat map editor, saved via AJAX (JSON)
// - Public cinema list filtered by the preferred state/area (header)
// ============================================================================
[Authorize(Roles = Roles.Admin)]
[AutoValidateAntiforgeryToken]
public class CinemaController(DB db, Helper hp) : Controller
{
    private const int PageSize = 10;

    // ========================================================================
    // PUBLIC
    // ========================================================================

    // GET: Cinema/List  (cinema cards — AJAX keyword search + state filter)
    //   /Cinema/List?search=sunway&state=Klang%20Valley&state=Penang&area=mine
    //   area=mine -> only cinemas in the preferred state/area (header)
    [AllowAnonymous]
    public IActionResult List(string? search, string[] state, string? area)
    {
        search = search?.Trim() ?? "";
        var location = hp.GetLocation();
        var now = DateTime.Now;
        var to = DateTime.Today.AddDays(7);

        var q = db.Cinemas.Include(c => c.Halls).AsQueryable();

        if (search != "")
        {
            q = q.Where(c => c.Name.Contains(search) || c.Address.Contains(search) || c.State.Contains(search));
        }

        if (state.Length > 0)
        {
            q = q.Where(c => state.Contains(c.State));
        }

        if (area == "mine" && location != null)
        {
            q = q.Where(c => c.State == location);
        }

        var cinemas = q.OrderBy(c => c.Name).ToList();

        // Cinema id -> number of different movies showing in the next 7 days
        var ids = cinemas.Select(c => c.Id).ToList();
        ViewBag.MovieCount = db.Showtimes
                               .Where(s => ids.Contains(s.Hall.CinemaId) &&
                                           s.Status == ShowtimeStatus.Scheduled &&
                                           s.StartTime > now && s.StartTime < to)
                               .Select(s => new { s.Hall.CinemaId, s.MovieId })
                               .Distinct()
                               .GroupBy(x => x.CinemaId)
                               .Select(g => new { g.Key, Count = g.Count() })
                               .ToDictionary(x => x.Key, x => x.Count);

        if (Request.Headers.XRequestedWith == "XMLHttpRequest") return PartialView("_List", cinemas);

        ViewBag.Search = search;
        ViewBag.State = state;
        ViewBag.Area = area;
        ViewBag.Location = location;
        ViewBag.States = db.Cinemas.Select(c => c.State).Distinct().OrderBy(s => s).ToList();

        return View(cinemas);
    }

    // GET: Cinema/Showtimes?id=5
    //   Sidebar: cinemas in the preferred state/area (header), grouped by state
    //            (or in the selected cinema's state if it is outside that area)
    //   Panel:   movies + showtimes (next 7 days) of the selected cinema
    //   AJAX:    returns the panel only (_CinemaShowtimes) when a cinema is clicked
    [AllowAnonymous]
    public IActionResult Showtimes(int? id)
    {
        var location = hp.GetLocation();
        var selected = id == null ? null : db.Cinemas.Find(id);

        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
        {
            if (selected == null) return NotFound();
            return PartialView("_CinemaShowtimes", CinemaShowtimes(selected));
        }

        // Sidebar area: header location, unless the chosen cinema is elsewhere
        var area = selected != null && location != null && selected.State != location ? selected.State : location;

        var cinemas = db.Cinemas
                        .Where(c => area == null || c.State == area)
                        .OrderBy(c => c.State).ThenBy(c => c.Name)
                        .ToList();

        // Selected cinema: ?id=..., otherwise the first in the list
        var cinema = selected ?? cinemas.FirstOrDefault();

        // Filter panel options (movies that are not ended)
        var active = db.Movies.Where(m => m.Status != MovieStatus.Ended);
        ViewBag.Genres = db.Genres.Where(g => g.Movies.Any(m => m.Status != MovieStatus.Ended)).OrderBy(g => g.Name).Select(g => g.Name).ToList();
        ViewBag.Languages = active.Select(m => m.Language).Distinct().OrderBy(l => l).ToList();
        ViewBag.Cinemas = cinemas;
        ViewBag.Location = location;

        return View(cinema == null ? null : CinemaShowtimes(cinema));
    }

    // Movies + showtimes of one cinema for the next 7 days
    private CinemaShowtimesVM CinemaShowtimes(Cinema cinema)
    {
        var now = DateTime.Now;
        var to = DateTime.Today.AddDays(7);

        var showtimes = db.Showtimes
                          .Include(s => s.Hall)
                          .Include(s => s.Movie).ThenInclude(m => m.Genre)
                          .Where(s => s.Hall.CinemaId == cinema.Id &&
                                      s.Status == ShowtimeStatus.Scheduled &&
                                      s.StartTime > now && s.StartTime < to)
                          .OrderBy(s => s.StartTime)
                          .ToList();

        return new()
        {
            Cinema = cinema,
            Halls = db.Halls.Where(h => h.CinemaId == cinema.Id).OrderBy(h => h.Name).Select(h => h.Name).ToList(),
            Showtimes = showtimes,
            SeatsLeft = SeatCount.Left(db, showtimes),
            Capacity = SeatCount.Capacity(db, showtimes),
        };
    }

    // ========================================================================
    // Cinema
    // ========================================================================

    // GET: Cinema  (AJAX search / filter / sort / paging)
    public IActionResult Index(string? search, string? state, string? sort, string? dir, int page = 1)
    {
        search = search?.Trim() ?? "";
        sort = sort is "name" or "state" or "halls" ? sort : "id";
        dir = dir == "desc" ? "desc" : "asc";

        var q = db.Cinemas.Include(c => c.Halls).AsQueryable();

        if (search != "")
        {
            q = q.Where(c => c.Name.Contains(search) ||
                             c.Address.Contains(search) ||
                             (c.Phone != null && c.Phone.Contains(search)));
        }

        if (!string.IsNullOrEmpty(state)) q = q.Where(c => c.State == state);

        q = (sort, dir) switch
        {
            ("name", "asc")   => q.OrderBy(c => c.Name),
            ("name", "desc")  => q.OrderByDescending(c => c.Name),
            ("state", "asc")  => q.OrderBy(c => c.State),
            ("state", "desc") => q.OrderByDescending(c => c.State),
            ("halls", "asc")  => q.OrderBy(c => c.Halls.Count),
            ("halls", "desc") => q.OrderByDescending(c => c.Halls.Count),
            (_, "desc")       => q.OrderByDescending(c => c.Id),
            _                 => q.OrderBy(c => c.Id),
        };

        var model = PagedList<Cinema>.Create(q, page, PageSize);

        ViewBag.Search = search;
        ViewBag.State = state;
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
        {
            return PartialView("_Index", model);
        }

        return View(model);
    }

    // GET: Cinema/Detail/1  (cinema + its halls)
    public IActionResult Detail(int id)
    {
        var c = db.Cinemas
                  .Include(c => c.Halls.OrderBy(h => h.Name))
                  .FirstOrDefault(c => c.Id == id);

        if (c == null) return NotFound();

        var hallIds = c.Halls.Select(h => h.Id).ToList();
        var now = DateTime.Now;

        ViewBag.ActiveSeats = db.Seats
                                .Where(s => hallIds.Contains(s.HallId) && s.IsActive)
                                .GroupBy(s => s.HallId)
                                .Select(g => new { g.Key, Count = g.Count() })
                                .ToDictionary(x => x.Key, x => x.Count);

        ViewBag.TotalSeats = db.Seats
                               .Where(s => hallIds.Contains(s.HallId))
                               .GroupBy(s => s.HallId)
                               .Select(g => new { g.Key, Count = g.Count() })
                               .ToDictionary(x => x.Key, x => x.Count);

        ViewBag.Upcoming = db.Showtimes
                             .Where(s => hallIds.Contains(s.HallId) && s.Status == ShowtimeStatus.Scheduled && s.StartTime > now)
                             .GroupBy(s => s.HallId)
                             .Select(g => new { g.Key, Count = g.Count() })
                             .ToDictionary(x => x.Key, x => x.Count);

        return View(c);
    }

    // GET: Cinema/CheckName  (used by [Remote])
    public IActionResult CheckName(string name, int id)
    {
        name = name?.Trim() ?? "";
        return Json(!db.Cinemas.Any(c => c.Name == name && c.Id != id));
    }

    // GET: Cinema/Create
    public IActionResult Create()
    {
        return View("Form", new CinemaVM());
    }

    // POST: Cinema/Create
    [HttpPost]
    public IActionResult Create(CinemaVM vm)
    {
        ValidateCinema(vm);
        if (!ModelState.IsValid) return View("Form", vm);

        var c = new Cinema();
        CopyToCinema(vm, c);
        db.Cinemas.Add(c);
        db.SaveChanges();

        TempData["Info"] = $"Cinema \"{c.Name}\" created. Add halls to it now.";
        return RedirectToAction("Detail", new { id = c.Id });
    }

    // GET: Cinema/Edit/1
    public IActionResult Edit(int id)
    {
        var c = db.Cinemas.Find(id);
        if (c == null) return NotFound();

        var vm = new CinemaVM
        {
            Id = c.Id,
            Name = c.Name,
            Address = c.Address,
            State = c.State,
            Phone = c.Phone,
        };

        return View("Form", vm);
    }

    // POST: Cinema/Edit/1
    [HttpPost]
    public IActionResult Edit(CinemaVM vm)
    {
        var c = db.Cinemas.Find(vm.Id);
        if (c == null) return NotFound();

        ValidateCinema(vm);
        if (!ModelState.IsValid) return View("Form", vm);

        CopyToCinema(vm, c);
        db.SaveChanges();

        TempData["Info"] = $"Cinema \"{c.Name}\" updated.";
        return RedirectToAction("Detail", new { id = c.Id });
    }

    // POST: Cinema/Delete/1
    [HttpPost]
    public IActionResult Delete(int id)
    {
        var c = db.Cinemas.Find(id);
        if (c == null) return NotFound();

        if (db.Showtimes.Any(s => s.Hall.CinemaId == id))
        {
            TempData["Info"] = $"\"{c.Name}\" has showtimes and cannot be deleted.";
            return RedirectToAction("Detail", new { id });
        }

        db.Cinemas.Remove(c);   // halls & seats deleted by cascade
        db.SaveChanges();

        TempData["Info"] = $"Cinema \"{c.Name}\" deleted.";
        return RedirectToAction("Index");
    }

    // ========================================================================
    // Hall
    // ========================================================================

    // GET: Cinema/CreateHall?cinemaId=1
    public IActionResult CreateHall(int cinemaId)
    {
        var c = db.Cinemas.Include(c => c.Halls).FirstOrDefault(c => c.Id == cinemaId);
        if (c == null) return NotFound();

        var vm = new HallVM
        {
            CinemaId = c.Id,
            CinemaName = c.Name,
            Name = $"Hall {c.Halls.Count + 1}",
            Rows = 8,
            Columns = 10,
            PremiumRows = 2,
            CoupleRows = 1,
        };

        return View("HallForm", vm);
    }

    // POST: Cinema/CreateHall
    [HttpPost]
    public IActionResult CreateHall(HallVM vm)
    {
        var c = db.Cinemas.Find(vm.CinemaId);
        if (c == null) return NotFound();

        ValidateHall(vm);

        if (vm.Rows != null && vm.PremiumRows + vm.CoupleRows > vm.Rows)
        {
            ModelState.AddModelError("PremiumRows", "Premium rows + couple rows cannot be more than the number of rows.");
        }

        if (!ModelState.IsValid)
        {
            vm.CinemaName = c.Name;
            return View("HallForm", vm);
        }

        var hall = new Hall
        {
            CinemaId = c.Id,
            Name = vm.Name.Trim(),
            Rows = vm.Rows!.Value,
            Columns = vm.Columns!.Value,
        };

        // Layout: front rows Standard, then Premium, back rows Couple
        var categories = db.SeatCategories.ToList();
        var standard = FindCategory(categories, "Standard");
        var premium = FindCategory(categories, "Premium");
        var couple = FindCategory(categories, "Couple");

        for (int r = 0; r < hall.Rows; r++)
        {
            int fromBack = hall.Rows - r;   // 1 = last row
            var category = fromBack <= vm.CoupleRows ? couple
                         : fromBack <= vm.CoupleRows + vm.PremiumRows ? premium
                         : standard;

            for (int n = 1; n <= hall.Columns; n++)
            {
                hall.Seats.Add(new Seat { Row = RowName(r), Number = n, SeatCategoryId = category.Id });
            }
        }

        db.Halls.Add(hall);
        db.SaveChanges();

        TempData["Info"] = $"{hall.Name} created with {hall.Seats.Count} seats.";
        return RedirectToAction("Seats", new { id = hall.Id });
    }

    // GET: Cinema/EditHall/1
    public IActionResult EditHall(int id)
    {
        var h = db.Halls.Include(h => h.Cinema).FirstOrDefault(h => h.Id == id);
        if (h == null) return NotFound();

        var vm = new HallVM
        {
            Id = h.Id,
            CinemaId = h.CinemaId,
            CinemaName = h.Cinema.Name,
            Name = h.Name,
            Rows = h.Rows,
            Columns = h.Columns,
            HasShowtimes = db.Showtimes.Any(s => s.HallId == id),
        };

        return View("HallForm", vm);
    }

    // POST: Cinema/EditHall/1
    // Size can only be changed when the hall has no showtimes:
    // seats outside the new size are removed, new seats are added as Standard.
    [HttpPost]
    public IActionResult EditHall(HallVM vm)
    {
        var h = db.Halls.Include(h => h.Cinema).Include(h => h.Seats).FirstOrDefault(h => h.Id == vm.Id);
        if (h == null) return NotFound();

        vm.CinemaId = h.CinemaId;
        vm.HasShowtimes = db.Showtimes.Any(s => s.HallId == h.Id);

        ValidateHall(vm);

        bool resized = vm.Rows != h.Rows || vm.Columns != h.Columns;
        if (resized && vm.HasShowtimes)
        {
            ModelState.AddModelError("Rows", "Hall size cannot be changed because it already has showtimes.");
        }

        if (!ModelState.IsValid)
        {
            vm.CinemaName = h.Cinema.Name;
            return View("HallForm", vm);
        }

        h.Name = vm.Name.Trim();

        if (resized)
        {
            h.Rows = vm.Rows!.Value;
            h.Columns = vm.Columns!.Value;

            var rowNames = Enumerable.Range(0, h.Rows).Select(RowName).ToList();

            // Remove seats outside the new size
            var removed = h.Seats.Where(s => !rowNames.Contains(s.Row) || s.Number > h.Columns).ToList();
            db.Seats.RemoveRange(removed);

            // Add missing seats
            var standard = FindCategory(db.SeatCategories.ToList(), "Standard");
            foreach (var row in rowNames)
            {
                for (int n = 1; n <= h.Columns; n++)
                {
                    if (!h.Seats.Any(s => s.Row == row && s.Number == n))
                    {
                        h.Seats.Add(new Seat { Row = row, Number = n, SeatCategoryId = standard.Id });
                    }
                }
            }
        }

        db.SaveChanges();

        TempData["Info"] = $"{h.Name} updated.";
        return RedirectToAction("Detail", new { id = h.CinemaId });
    }

    // POST: Cinema/DeleteHall/1
    [HttpPost]
    public IActionResult DeleteHall(int id)
    {
        var h = db.Halls.Find(id);
        if (h == null) return NotFound();

        if (db.Showtimes.Any(s => s.HallId == id))
        {
            TempData["Info"] = $"{h.Name} has showtimes and cannot be deleted.";
        }
        else
        {
            db.Halls.Remove(h);   // seats deleted by cascade
            db.SaveChanges();
            TempData["Info"] = $"{h.Name} deleted.";
        }

        return RedirectToAction("Detail", new { id = h.CinemaId });
    }

    // ========================================================================
    // Seat Maintenance (seat map editor)
    // ========================================================================

    // GET: Cinema/Seats/1
    public IActionResult Seats(int id)
    {
        var h = db.Halls
                  .Include(h => h.Cinema)
                  .Include(h => h.Seats.OrderBy(s => s.Row).ThenBy(s => s.Number))
                  .ThenInclude(s => s.SeatCategory)
                  .FirstOrDefault(h => h.Id == id);

        if (h == null) return NotFound();

        ViewBag.Categories = db.SeatCategories.OrderBy(c => c.DefaultPrice).ToList();
        return View(h);
    }

    // POST: Cinema/SaveSeats/1  (AJAX, JSON body: [{ id, seatCategoryId, isActive }])
    [HttpPost]
    public IActionResult SaveSeats(int id, [FromBody] List<SeatUpdate> seats)
    {
        var h = db.Halls.Include(h => h.Seats).FirstOrDefault(h => h.Id == id);
        if (h == null) return NotFound();

        var categoryIds = db.SeatCategories.Select(c => c.Id).ToHashSet();
        var now = DateTime.Now;

        // Seats booked for upcoming showtimes cannot be disabled
        var bookedSeatIds = db.Tickets
                              .Where(t => t.Seat.HallId == id &&
                                          t.Booking.Status != BookingStatus.Cancelled &&
                                          t.Booking.Showtime.Status == ShowtimeStatus.Scheduled &&
                                          t.Booking.Showtime.StartTime > now)
                              .Select(t => t.SeatId)
                              .ToHashSet();

        int changed = 0;
        List<string> skipped = [];

        foreach (var u in seats)
        {
            var seat = h.Seats.FirstOrDefault(s => s.Id == u.Id);
            if (seat == null || !categoryIds.Contains(u.SeatCategoryId)) continue;

            if (seat.IsActive && !u.IsActive && bookedSeatIds.Contains(seat.Id))
            {
                skipped.Add(seat.Code);
                continue;
            }

            if (seat.SeatCategoryId != u.SeatCategoryId || seat.IsActive != u.IsActive)
            {
                seat.SeatCategoryId = u.SeatCategoryId;
                seat.IsActive = u.IsActive;
                changed++;
            }
        }

        db.SaveChanges();

        return Json(new { changed, skipped });
    }

    // ========================================================================
    // Seat Categories
    // ========================================================================

    // GET: Cinema/Categories
    public IActionResult Categories()
    {
        var list = db.SeatCategories.Include(c => c.Seats).OrderBy(c => c.DefaultPrice).ToList();
        return View(list);
    }

    // GET: Cinema/CheckCategory  (used by [Remote])
    public IActionResult CheckCategory(string name, int id)
    {
        name = name?.Trim() ?? "";
        return Json(!db.SeatCategories.Any(c => c.Name == name && c.Id != id));
    }

    // GET: Cinema/CreateCategory
    public IActionResult CreateCategory()
    {
        return View("CategoryForm", new SeatCategoryVM { DefaultPrice = 20 });
    }

    // POST: Cinema/CreateCategory
    [HttpPost]
    public IActionResult CreateCategory(SeatCategoryVM vm)
    {
        ValidateCategory(vm);
        if (!ModelState.IsValid) return View("CategoryForm", vm);

        var c = new SeatCategory
        {
            Name = vm.Name.Trim(),
            DefaultPrice = vm.DefaultPrice!.Value,
            Color = vm.Color,
        };

        db.SeatCategories.Add(c);
        db.SaveChanges();

        TempData["Info"] = $"Seat category \"{c.Name}\" created.";
        return RedirectToAction("Categories");
    }

    // GET: Cinema/EditCategory/1
    public IActionResult EditCategory(int id)
    {
        var c = db.SeatCategories.Find(id);
        if (c == null) return NotFound();

        var vm = new SeatCategoryVM
        {
            Id = c.Id,
            Name = c.Name,
            DefaultPrice = c.DefaultPrice,
            Color = c.Color,
        };

        return View("CategoryForm", vm);
    }

    // POST: Cinema/EditCategory/1
    [HttpPost]
    public IActionResult EditCategory(SeatCategoryVM vm)
    {
        var c = db.SeatCategories.Find(vm.Id);
        if (c == null) return NotFound();

        ValidateCategory(vm);
        if (!ModelState.IsValid) return View("CategoryForm", vm);

        c.Name = vm.Name.Trim();
        c.DefaultPrice = vm.DefaultPrice!.Value;
        c.Color = vm.Color;
        db.SaveChanges();

        TempData["Info"] = $"Seat category \"{c.Name}\" updated.";
        return RedirectToAction("Categories");
    }

    // POST: Cinema/DeleteCategory/1
    [HttpPost]
    public IActionResult DeleteCategory(int id)
    {
        var c = db.SeatCategories.Find(id);
        if (c == null) return NotFound();

        if (db.Seats.Any(s => s.SeatCategoryId == id))
        {
            TempData["Info"] = $"\"{c.Name}\" is used by seats and cannot be deleted.";
        }
        else if (db.SeatCategories.Count() <= 1)
        {
            TempData["Info"] = "At least one seat category is required.";
        }
        else
        {
            db.ShowtimePrices.RemoveRange(db.ShowtimePrices.Where(p => p.SeatCategoryId == id));
            db.SeatCategories.Remove(c);
            db.SaveChanges();
            TempData["Info"] = $"Seat category \"{c.Name}\" deleted.";
        }

        return RedirectToAction("Categories");
    }

    // ========================================================================
    // Private helpers
    // ========================================================================

    private void ValidateCinema(CinemaVM vm)
    {
        vm.Name = vm.Name?.Trim() ?? "";

        if (IsValid("Name") && db.Cinemas.Any(c => c.Name == vm.Name && c.Id != vm.Id))
        {
            ModelState.AddModelError("Name", "Cinema name already exists.");
        }

        if (IsValid("State") && !MalaysiaStates.All.Contains(vm.State))
        {
            ModelState.AddModelError("State", "Invalid state.");
        }
    }

    private void ValidateHall(HallVM vm)
    {
        vm.Name = vm.Name?.Trim() ?? "";

        if (IsValid("Name") && db.Halls.Any(h => h.CinemaId == vm.CinemaId && h.Name == vm.Name && h.Id != vm.Id))
        {
            ModelState.AddModelError("Name", "This cinema already has a hall with the same name.");
        }
    }

    private void ValidateCategory(SeatCategoryVM vm)
    {
        vm.Name = vm.Name?.Trim() ?? "";

        if (IsValid("Name") && db.SeatCategories.Any(c => c.Name == vm.Name && c.Id != vm.Id))
        {
            ModelState.AddModelError("Name", "Category name already exists.");
        }
    }

    private bool IsValid(string key)
    {
        return ModelState.GetFieldValidationState(key) == ModelValidationState.Valid;
    }

    private static void CopyToCinema(CinemaVM vm, Cinema c)
    {
        c.Name = vm.Name.Trim();
        c.Address = vm.Address.Trim();
        c.State = vm.State;
        c.Phone = vm.Phone;
    }

    // Row index 0 -> "A", 1 -> "B" ...
    private static string RowName(int index) => ((char)('A' + index)).ToString();

    // Find category by name, otherwise the cheapest one
    private static SeatCategory FindCategory(List<SeatCategory> list, string name)
    {
        return list.FirstOrDefault(c => c.Name == name) ?? list.OrderBy(c => c.DefaultPrice).First();
    }
}
