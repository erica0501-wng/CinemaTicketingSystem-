using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 1 & 2: Security, Member Registration, Profile
// PIC: Yong Qiyuan
// TODO: Login (blocking + captcha), Logout, Register (+ OTP email verification),
//       Forgot/Reset Password, Profile (photo upload/crop/rotate/webcam),
//       Change Password
// ============================================================================
// Inject DB when you need it:  AccountController(DB db, Helper hp)
public class AccountController(Helper hp) : Controller
{
    // GET: Account/Login
    public IActionResult Login(string? returnURL)
    {
        return View("ComingSoon");
    }

    // POST: Account/Logout
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await hp.SignOut();
        return RedirectToAction("Index", "Home");
    }

    // GET: Account/Register
    public IActionResult Register()
    {
        return View("ComingSoon");
    }

    // GET: Account/ForgotPassword
    public IActionResult ForgotPassword()
    {
        return View("ComingSoon");
    }

    // GET: Account/Profile
    [Authorize]
    public IActionResult Profile()
    {
        return View("ComingSoon");
    }

    // GET: Account/ChangePassword
    [Authorize]
    public IActionResult ChangePassword()
    {
        return View("ComingSoon");
    }

    // GET: Account/AccessDenied
    public IActionResult AccessDenied(string? returnURL)
    {
        return View();
    }
}
