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
        var q = Filter(role, search, status);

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

        Record(LogAction.Created, u);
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

        // What changed (for the activity log) - compare before overwriting
        var changes = new List<string>();
        if (u.Name != vm.Name.Trim()) changes.Add($"Name: {u.Name} -> {vm.Name.Trim()}");
        if ((u.Phone ?? "") != (vm.Phone ?? "")) changes.Add("Phone changed");
        if (u is Member { IsEmailVerified: var wasVerified } && wasVerified != vm.IsEmailVerified)
            changes.Add(vm.IsEmailVerified ? "Email marked verified" : "Email marked unverified");
        if (vm.Photo != null) changes.Add("Photo replaced");
        else if (vm.RemovePhoto && u.PhotoURL != null) changes.Add("Photo removed");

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

        Record(LogAction.Updated, u, changes.Count == 0 ? "No changes" : string.Join("; ", changes));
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
            Record(LogAction.Deleted, u);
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
            Record(LogAction.Blocked, u);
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
        Record(LogAction.Unblocked, u);
        db.SaveChanges();

        TempData["Info"] = $"{u.Name} has been unblocked.";
        return Back(u);
    }

    // ------------------------------------------------------------------------
    // Activity log (who did what to which account)
    // ------------------------------------------------------------------------

    // GET: User/Log   (AJAX search / filter / sort / paging)
    public IActionResult Log(string? search, string? status, string? sort, string? dir, int page = 1)
    {
        search = search?.Trim() ?? "";
        sort = sort is "time" or "admin" or "action" or "target" ? sort : "time";
        dir = dir == "asc" ? "asc" : "desc";

        var q = db.ActivityLogs.AsQueryable();

        if (search != "")
        {
            q = q.Where(l => l.AdminName.Contains(search) || l.TargetName.Contains(search) ||
                             (l.Details != null && l.Details.Contains(search)));
        }

        if (status != null && LogAction.All.Contains(status)) q = q.Where(l => l.Action == status);

        q = (sort, dir) switch
        {
            ("admin", "asc")    => q.OrderBy(l => l.AdminName).ThenByDescending(l => l.Id),
            ("admin", "desc")   => q.OrderByDescending(l => l.AdminName).ThenByDescending(l => l.Id),
            ("action", "asc")   => q.OrderBy(l => l.Action).ThenByDescending(l => l.Id),
            ("action", "desc")  => q.OrderByDescending(l => l.Action).ThenByDescending(l => l.Id),
            ("target", "asc")   => q.OrderBy(l => l.TargetName).ThenByDescending(l => l.Id),
            ("target", "desc")  => q.OrderByDescending(l => l.TargetName).ThenByDescending(l => l.Id),
            (_, "asc")          => q.OrderBy(l => l.Id),
            _                   => q.OrderByDescending(l => l.Id),
        };

        var model = PagedList<ActivityLog>.Create(q, page, 15);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        if (Request.Headers.XRequestedWith == "XMLHttpRequest") return PartialView("_Log", model);

        ViewBag.Title = "Activity Log";
        return View(model);
    }

    // ------------------------------------------------------------------------
    // Login history (every sign-in attempt, success or failure)
    // ------------------------------------------------------------------------

    // GET: User/LoginHistory   (AJAX search / filter / sort / paging)
    public IActionResult LoginHistory(string? search, string? status, string? sort, string? dir, int page = 1)
    {
        search = search?.Trim() ?? "";
        sort = sort is "time" or "email" or "result" or "device" ? sort : "time";
        dir = dir == "asc" ? "asc" : "desc";

        var q = db.LoginHistories.AsQueryable();

        if (search != "")
        {
            q = q.Where(h => h.Email.Contains(search) || h.IpAddress.Contains(search) ||
                             h.Device.Contains(search) || (h.Reason != null && h.Reason.Contains(search)));
        }

        q = status switch
        {
            "success" => q.Where(h => h.Success),
            "failed"  => q.Where(h => !h.Success),
            _         => q,
        };

        q = (sort, dir) switch
        {
            ("email", "asc")    => q.OrderBy(h => h.Email).ThenByDescending(h => h.Id),
            ("email", "desc")   => q.OrderByDescending(h => h.Email).ThenByDescending(h => h.Id),
            ("result", "asc")   => q.OrderBy(h => h.Success).ThenByDescending(h => h.Id),
            ("result", "desc")  => q.OrderByDescending(h => h.Success).ThenByDescending(h => h.Id),
            ("device", "asc")   => q.OrderBy(h => h.Device).ThenByDescending(h => h.Id),
            ("device", "desc")  => q.OrderByDescending(h => h.Device).ThenByDescending(h => h.Id),
            (_, "asc")          => q.OrderBy(h => h.Id),
            _                   => q.OrderByDescending(h => h.Id),
        };

        var model = PagedList<LoginHistory>.Create(q, page, 15);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        if (Request.Headers.XRequestedWith == "XMLHttpRequest") return PartialView("_LoginHistory", model);

        // Failed attempts in the last 24 hours (quick security indicator)
        var since = DateTime.Now.AddDays(-1);
        ViewBag.FailedToday = db.LoginHistories.Count(h => !h.Success && h.Time > since);
        ViewBag.Title = "Login History";
        return View(model);
    }

    // ------------------------------------------------------------------------
    // Bulk actions & export
    // ------------------------------------------------------------------------

    // POST: User/Bulk   (action = block | unblock | delete, ids = selected rows)
    [HttpPost]
    public IActionResult Bulk(string action, int[] ids)
    {
        ids = ids.Distinct().ToArray();

        if (ids.Length == 0 || action is not ("block" or "unblock" or "delete"))
        {
            TempData["Info"] = "Select at least one account first.";
            return BackToList();
        }

        var me = hp.GetUserId();
        var users = db.Users.Where(u => ids.Contains(u.Id)).ToList();
        var withBookings = db.Bookings.Where(b => ids.Contains(b.MemberId)).Select(b => b.MemberId).Distinct().ToHashSet();
        int done = 0, skipped = 0;

        foreach (var u in users)
        {
            if (action == "unblock")
            {
                u.IsBlocked = false;
                u.FailedLoginCount = 0;
                u.LockoutEnd = null;
                Record(LogAction.Unblocked, u, "Bulk action");
                done++;
            }
            else if (u.Id == me || (action == "delete" && u is Member && withBookings.Contains(u.Id)))
            {
                skipped++;   // never block / delete yourself; members with bookings can only be blocked
            }
            else if (action == "block")
            {
                u.IsBlocked = true;
                Record(LogAction.Blocked, u, "Bulk action");
                done++;
            }
            else
            {
                hp.DeletePhoto(u.PhotoURL, "photos");
                Record(LogAction.Deleted, u, "Bulk action");
                db.Users.Remove(u);
                done++;
            }
        }

        db.SaveChanges();

        var past = action == "block" ? "blocked" : action == "unblock" ? "unblocked" : "deleted";
        TempData["Info"] = $"{done} account(s) {past}." +
                           (skipped > 0 ? $" {skipped} skipped (your own account, or a member with bookings)." : "");
        return BackToList();
    }

    // GET: User/Export?role=Member&search=&status=&format=pdf|csv   (current filter, all pages)
    public IActionResult Export(string role, string? search, string? status, string format = "pdf")
    {
        role = role == Roles.Admin ? Roles.Admin : Roles.Member;
        format = format == "csv" ? "csv" : "pdf";
        search = search?.Trim() ?? "";
        var now = DateTime.Now;

        var rows = Filter(role, search, status)
                   .OrderBy(u => u.Id)
                   .ToList()
                   .Select(u => new UserExportRow(
                       u.Id, u.Name, u.Email, u.Phone, role,
                       u.IsBlocked ? "Blocked" : u.LockoutEnd > now ? "Locked" : "Active",
                       u is Member m ? (m.IsEmailVerified ? "Yes" : "No") : "-",
                       u.CreatedAt))
                   .ToList();

        // Describe the filter on the PDF header
        var filters = new List<string>();
        if (search != "") filters.Add($"Search: \"{search}\"");
        if (!string.IsNullOrEmpty(status)) filters.Add($"Status: {status}");

        var file = UserExport.Build(format, $"{role} List", string.Join(", ", filters), rows);
        return File(file.Bytes, file.ContentType, $"{role.ToLower()}s-{DateTime.Now:yyyyMMdd-HHmm}.{file.Extension}");
    }

    // ------------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------------

    // Record an admin action. Saved together with the caller's next SaveChanges().
    private void Record(string action, User target, string? details = null)
    {
        db.ActivityLogs.Add(new ActivityLog
        {
            AdminId = hp.GetUserId(),
            AdminName = User.FindFirst(System.Security.Claims.ClaimTypes.GivenName)?.Value ?? "Unknown",
            Action = action,
            TargetId = target.Id == 0 ? null : target.Id,
            TargetName = target.Name,
            TargetRole = target.Role,
            Details = details,
        });
    }

    // Shared by List and Export: role + search + status filter
    private IQueryable<User> Filter(string role, string? search, string? status)
    {
        var now = DateTime.Now;

        // TPH: filter by child class (Discriminator column)
        IQueryable<User> q = role == Roles.Admin
            ? db.Users.Where(u => u is Admin)
            : db.Users.Where(u => u is Member);

        // Search
        if (!string.IsNullOrEmpty(search))
        {
            q = q.Where(u => u.Name.Contains(search) ||
                             u.Email.Contains(search) ||
                             (u.Phone != null && u.Phone.Contains(search)));
        }

        // Status filter
        return status switch
        {
            "active"     => q.Where(u => !u.IsBlocked),
            "blocked"    => q.Where(u => u.IsBlocked),
            "locked"     => q.Where(u => u.LockoutEnd > now),
            "unverified" => q.Where(u => u is Member && !((Member)u).IsEmailVerified),
            _            => q,
        };
    }

    // Back to the list the request came from (falls back to Members)
    private IActionResult BackToList()
    {
        var referer = Request.Headers.Referer.ToString();

        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Authority == Request.Host.Value)
        {
            return Redirect(uri.PathAndQuery);
        }

        return RedirectToAction("Members");
    }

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
