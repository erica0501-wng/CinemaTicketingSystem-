using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 2: Admin & Member Maintenance
// PIC: Yong Qiyuan
// - Admin / Member list with AJAX search, status filter, sorting & paging
// - Create, Detail, Edit, Delete
// - Block / Unblock (also clears login lockout)
// ============================================================================
[Authorize(Roles = Roles.Admin)]
[AutoValidateAntiforgeryToken]
public class UserController(DB db, Helper hp) : Controller
{
    private const int PageSize = 10;

    // ------------------------------------------------------------------------
    // List (AJAX search / filter / sort / paging)
    // ------------------------------------------------------------------------

    // GET: User/Admins
    public IActionResult Admins(string? search, string? status, string? sort, string? dir, int page = 1)
    {
        return List(Roles.Admin, search, status, sort, dir, page);
    }

    // GET: User/Members
    public IActionResult Members(string? search, string? status, string? sort, string? dir, int page = 1)
    {
        return List(Roles.Member, search, status, sort, dir, page);
    }

    private IActionResult List(string role, string? search, string? status, string? sort, string? dir, int page)
    {
        search = search?.Trim() ?? "";
        sort = sort is "name" or "email" or "phone" or "created" ? sort : "id";
        dir = dir == "desc" ? "desc" : "asc";
        var now = DateTime.Now;

        // TPH: filter by child class (Discriminator column)
        IQueryable<User> q = role == Roles.Admin
            ? db.Users.Where(u => u is Admin)
            : db.Users.Where(u => u is Member);

        // Search
        if (search != "")
        {
            q = q.Where(u => u.Name.Contains(search) ||
                             u.Email.Contains(search) ||
                             (u.Phone != null && u.Phone.Contains(search)));
        }

        // Status filter
        q = status switch
        {
            "active"     => q.Where(u => !u.IsBlocked),
            "blocked"    => q.Where(u => u.IsBlocked),
            "locked"     => q.Where(u => u.LockoutEnd > now),
            "unverified" => q.Where(u => u is Member && !((Member)u).IsEmailVerified),
            _            => q,
        };

        // Sort
        q = (sort, dir) switch
        {
            ("name", "asc")     => q.OrderBy(u => u.Name),
            ("name", "desc")    => q.OrderByDescending(u => u.Name),
            ("email", "asc")    => q.OrderBy(u => u.Email),
            ("email", "desc")   => q.OrderByDescending(u => u.Email),
            ("phone", "asc")    => q.OrderBy(u => u.Phone),
            ("phone", "desc")   => q.OrderByDescending(u => u.Phone),
            ("created", "asc")  => q.OrderBy(u => u.CreatedAt),
            ("created", "desc") => q.OrderByDescending(u => u.CreatedAt),
            (_, "desc")         => q.OrderByDescending(u => u.Id),
            _                   => q.OrderBy(u => u.Id),
        };

        var model = PagedList<User>.Create(q, page, PageSize);

        ViewBag.Role = role;
        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        // AJAX request -> only the table (partial view)
        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
        {
            return PartialView("_List", model);
        }

        ViewBag.Title = role == Roles.Admin ? "Admin Maintenance" : "Member Maintenance";
        return View("List", model);
    }

    // ------------------------------------------------------------------------
    // Detail
    // ------------------------------------------------------------------------

    // GET: User/Detail/5
    public IActionResult Detail(int id)
    {
        var u = db.Users.Find(id);
        if (u == null) return NotFound();

        if (u is Member)
        {
            var bookings = db.Bookings
                             .Include(b => b.Showtime).ThenInclude(s => s.Movie)
                             .Include(b => b.Tickets)
                             .Where(b => b.MemberId == id)
                             .OrderByDescending(b => b.BookingTime);

            ViewBag.BookingCount = bookings.Count();
            ViewBag.TotalSpent = bookings.Where(b => b.Status == BookingStatus.Paid).Sum(b => (decimal?)b.TotalAmount) ?? 0;
            ViewBag.Bookings = bookings.Take(10).ToList();
        }

        ViewBag.IsSelf = u.Id == hp.GetUserId();
        return View(u);
    }

    // ------------------------------------------------------------------------
    // Create
    // ------------------------------------------------------------------------

    // GET: User/Create?role=Admin
    public IActionResult Create(string role = Roles.Member)
    {
        var vm = new UserCreateVM { Role = role == Roles.Admin ? Roles.Admin : Roles.Member };
        return View(vm);
    }

    // POST: User/Create
    [HttpPost]
    public IActionResult Create(UserCreateVM vm)
    {
        vm.Role = vm.Role == Roles.Admin ? Roles.Admin : Roles.Member;
        vm.Email = vm.Email.Trim();

        if (ModelState.GetFieldValidationState("Email") == Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Valid &&
            db.Users.Any(u => u.Email == vm.Email))
        {
            ModelState.AddModelError("Email", "Email already registered.");
        }

        if (vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }

        if (!ModelState.IsValid) return View(vm);

        // Account created by admin is trusted -> email treated as verified
        User u = vm.Role == Roles.Admin ? new Admin() : new Member { IsEmailVerified = true };
        u.Email = vm.Email;
        u.Name = vm.Name.Trim();
        u.Phone = vm.Phone;
        u.Hash = hp.HashPassword(vm.Password);
        u.PhotoURL = vm.Photo != null ? hp.SavePhoto(vm.Photo, "photos") : null;

        db.Users.Add(u);
        db.SaveChanges();

        TempData["Info"] = $"{u.Role} {u.Name} created.";
        return RedirectToAction(ListAction(u));
    }

    // ------------------------------------------------------------------------
    // Edit
    // ------------------------------------------------------------------------

    // GET: User/Edit/5
    public IActionResult Edit(int id)
    {
        var u = db.Users.Find(id);
        if (u == null) return NotFound();

        var vm = new UserEditVM
        {
            Id = u.Id,
            Email = u.Email,
            Role = u.Role,
            PhotoURL = u.PhotoURL,
            Name = u.Name,
            Phone = u.Phone,
            IsEmailVerified = u is Member { IsEmailVerified: true },
        };

        return View(vm);
    }

    // POST: User/Edit/5
    [HttpPost]
    public async Task<IActionResult> Edit(UserEditVM vm)
    {
        var u = db.Users.Find(vm.Id);
        if (u == null) return NotFound();

        if (vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }

        if (!ModelState.IsValid)
        {
            vm.Email = u.Email;
            vm.Role = u.Role;
            vm.PhotoURL = u.PhotoURL;
            return View(vm);
        }

        u.Name = vm.Name.Trim();
        u.Phone = vm.Phone;
        if (u is Member m) m.IsEmailVerified = vm.IsEmailVerified;

        if (vm.Photo != null)
        {
            hp.DeletePhoto(u.PhotoURL, "photos");
            u.PhotoURL = hp.SavePhoto(vm.Photo, "photos");
        }
        else if (vm.RemovePhoto)
        {
            hp.DeletePhoto(u.PhotoURL, "photos");
            u.PhotoURL = null;
        }

        db.SaveChanges();

        // Editing own account -> sign in again so navbar name / photo are refreshed
        if (u.Id == hp.GetUserId())
        {
            var auth = await HttpContext.AuthenticateAsync();
            await hp.SignIn(u, auth.Properties?.IsPersistent ?? false);
        }

        TempData["Info"] = $"{u.Role} {u.Name} updated.";
        return RedirectToAction("Detail", new { id = u.Id });
    }

    // ------------------------------------------------------------------------
    // Delete / Block / Unblock
    // ------------------------------------------------------------------------

    // POST: User/Delete/5
    [HttpPost]
    public IActionResult Delete(int id)
    {
        var u = db.Users.Find(id);
        if (u == null) return NotFound();

        if (u.Id == hp.GetUserId())
        {
            TempData["Info"] = "You cannot delete your own account.";
        }
        else if (u is Member && db.Bookings.Any(b => b.MemberId == id))
        {
            TempData["Info"] = $"{u.Name} has booking records and cannot be deleted. Block the account instead.";
        }
        else
        {
            hp.DeletePhoto(u.PhotoURL, "photos");
            db.Users.Remove(u);   // tokens are deleted by cascade
            db.SaveChanges();

            TempData["Info"] = $"{u.Role} {u.Name} deleted.";
            return RedirectToAction(ListAction(u));
        }

        return Back(u);
    }

    // POST: User/Block/5
    [HttpPost]
    public IActionResult Block(int id)
    {
        var u = db.Users.Find(id);
        if (u == null) return NotFound();

        if (u.Id == hp.GetUserId())
        {
            TempData["Info"] = "You cannot block your own account.";
        }
        else
        {
            u.IsBlocked = true;
            db.SaveChanges();
            TempData["Info"] = $"{u.Name} has been blocked.";
        }

        return Back(u);
    }

    // POST: User/Unblock/5
    [HttpPost]
    public IActionResult Unblock(int id)
    {
        var u = db.Users.Find(id);
        if (u == null) return NotFound();

        u.IsBlocked = false;
        u.FailedLoginCount = 0;
        u.LockoutEnd = null;
        db.SaveChanges();

        TempData["Info"] = $"{u.Name} has been unblocked.";
        return Back(u);
    }

    // ------------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------------

    private static string ListAction(User u) => u is Admin ? "Admins" : "Members";

    // Return to the page that sent the request (keeps search / sort / page)
    private IActionResult Back(User u)
    {
        var referer = Request.Headers.Referer.ToString();

        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
            uri.Authority == Request.Host.Value)
        {
            return Redirect(uri.PathAndQuery);
        }

        return RedirectToAction(ListAction(u));
    }
}
