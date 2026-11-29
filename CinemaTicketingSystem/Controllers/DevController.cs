using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// !!! DEVELOPMENT ONLY — DELETE THIS FILE BEFORE SUBMISSION !!!
// Quick login so everyone can test Admin / Member pages while the real
// Login page (Account/Login) is still being built.
//   /Dev/Login?email=admin@cinema.com
//   /Dev/Login?email=member1@cinema.com
// Returns 404 when not running in Development environment.
// ============================================================================
public class DevController(DB db, Helper hp, IWebHostEnvironment en) : Controller
{
    public async Task<IActionResult> Login(string email = "admin@cinema.com")
    {
        if (!en.IsDevelopment()) return NotFound();

        var u = db.Users.FirstOrDefault(u => u.Email == email);
        if (u == null) return NotFound();

        await hp.SignIn(u, false);
        TempData["Info"] = $"[DEV] Logged in as {u.Name} ({u.Role}).";
        return Redirect("/");
    }
}
