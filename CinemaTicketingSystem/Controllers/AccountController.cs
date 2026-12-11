using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SkiaSharp;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace CinemaTicketingSystem.Controllers;

// ============================================================================
// Module 1 & 2: Security, Member Registration, Profile
// PIC: Yong Qiyuan
// - Login (captcha + blocking after too many failed attempts), Logout
// - Register (+ OTP email verification)
// - Forgot / Reset Password (token link sent by email)
// - Profile (photo upload), Change Password
// ============================================================================
public class AccountController(DB db, Helper hp, IWebHostEnvironment en) : Controller
{
    private const int MaxFailedLogin = 3;      // failed attempts before lockout
    private const int LockoutMinutes = 5;      // lockout duration
    private const int OtpMinutes = 10;         // OTP validity
    private const int OtpResendSeconds = 60;   // wait before requesting another OTP
    private const int ResetLinkMinutes = 30;   // password reset link validity

    // ------------------------------------------------------------------------
    // Remote validation & Captcha
    // ------------------------------------------------------------------------

    // GET: Account/CheckEmail  (used by [Remote] — true = email is available)
    public IActionResult CheckEmail(string email)
    {
        var e = email.Trim();

        // An email whose account was never verified (OTP not completed) can be registered again
        var taken = db.Users.Any(u => u.Email == e) &&
                    !db.Members.Any(m => m.Email == e && !m.IsEmailVerified);

        return Json(!taken);
    }

    // GET: Account/Captcha  (image, answer kept in TempData for one request)
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Captcha()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O, 1/I
        var code = RandomNumberGenerator.GetString(chars, 5);
        TempData["Captcha"] = code;

        const int width = 160, height = 50;
        var rnd = Random.Shared;

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(235, 235, 235));

        using var paint = new SKPaint { IsAntialias = true };

        // Noise lines
        paint.StrokeWidth = 1.5f;
        for (int i = 0; i < 8; i++)
        {
            paint.Color = new SKColor((byte)rnd.Next(100, 200), (byte)rnd.Next(100, 200), (byte)rnd.Next(100, 200));
            canvas.DrawLine(rnd.Next(width), rnd.Next(height), rnd.Next(width), rnd.Next(height), paint);
        }

        // Characters (random color + rotation)
        using var font = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 32);
        for (int i = 0; i < code.Length; i++)
        {
            paint.Color = new SKColor((byte)rnd.Next(0, 120), (byte)rnd.Next(0, 120), (byte)rnd.Next(0, 120));
            canvas.Save();
            canvas.Translate(14 + i * 28, 37);
            canvas.RotateDegrees(rnd.Next(-25, 26));
            canvas.DrawText(code[i].ToString(), 0, 0, font, paint);
            canvas.Restore();
        }

        // Noise dots
        for (int i = 0; i < 150; i++)
        {
            paint.Color = new SKColor((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256));
            canvas.DrawPoint(rnd.Next(width), rnd.Next(height), paint);
        }

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return File(data.ToArray(), "image/png");
    }

    // ------------------------------------------------------------------------
    // Login / Logout
    // ------------------------------------------------------------------------

    // GET: Account/Login
    public IActionResult Login(string? returnURL)
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect("/");

        ViewBag.ReturnURL = returnURL;
        return View();
    }

    // POST: Account/Login
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVM vm, string? returnURL)
    {
        ViewBag.ReturnURL = returnURL;

        // (1) Captcha (single use)
        var captcha = TempData["Captcha"] as string;
        if (IsValid("Captcha") &&
            !string.Equals(captcha, vm.Captcha.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Captcha", "Incorrect code. Please try again.");
        }

        if (!ModelState.IsValid) return View(vm);

        var u = db.Users.FirstOrDefault(u => u.Email == vm.Email.Trim());

        if (u == null)
        {
            RecordLogin(null, vm.Email, "Unknown email");
            ModelState.AddModelError("", "Invalid email or password.");
            return View(vm);
        }

        // (2) Login blocking — still locked?
        if (u.LockoutEnd > DateTime.Now)
        {
            RecordLogin(u, vm.Email, "Account locked");
            ModelState.AddModelError("", LockoutMessage(u.LockoutEnd.Value));
            return View(vm);
        }

        // (3) Password
        if (!hp.VerifyPassword(u.Hash, vm.Password))
        {
            u.FailedLoginCount++;

            if (u.FailedLoginCount >= MaxFailedLogin)
            {
                u.FailedLoginCount = 0;
                u.LockoutEnd = DateTime.Now.AddMinutes(LockoutMinutes);
                ModelState.AddModelError("", LockoutMessage(u.LockoutEnd.Value));
            }
            else
            {
                int left = MaxFailedLogin - u.FailedLoginCount;
                ModelState.AddModelError("", $"Invalid email or password. {left} attempt(s) left before your account is locked.");
            }

            db.SaveChanges();
            RecordLogin(u, vm.Email, u.LockoutEnd > DateTime.Now ? "Wrong password (account locked)" : "Wrong password");
            return View(vm);
        }

        // (4) Blocked by admin
        if (u.IsBlocked)
        {
            RecordLogin(u, vm.Email, "Account blocked");
            ModelState.AddModelError("", "Your account has been blocked. Please contact the cinema administrator.");
            return View(vm);
        }

        u.FailedLoginCount = 0;
        u.LockoutEnd = null;
        db.SaveChanges();

        // (5) Member must verify email first
        if (u is Member { IsEmailVerified: false } m)
        {
            RecordLogin(u, vm.Email, "Email not verified");
            if (SendOtp(m)) TempData["Info"] = "Please verify your email. An OTP has been sent to " + m.Email;
            return RedirectToAction("VerifyEmail", new { email = m.Email });
        }

        RecordLogin(u, vm.Email);
        await hp.SignIn(u, vm.RememberMe);
        TempData["Info"] = $"Welcome back, {u.Name}!";

        if (!string.IsNullOrEmpty(returnURL) && Url.IsLocalUrl(returnURL))
        {
            return Redirect(returnURL);
        }

        // Admins land on the dashboard; members go to the home page
        return u is Admin ? RedirectToAction("Index", "Admin") : Redirect("/");
    }

    // POST: Account/Logout
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await hp.SignOut();
        TempData["Info"] = "You have logged out.";
        return RedirectToAction("Index", "Home");
    }

    // GET: Account/AccessDenied
    public IActionResult AccessDenied(string? returnURL)
    {
        return View();
    }

    // ------------------------------------------------------------------------
    // Register + Email Verification (OTP)
    // ------------------------------------------------------------------------

    // GET: Account/Register
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect("/");

        return View();
    }

    // POST: Account/Register
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Register(RegisterVM vm)
    {
        vm.Email = vm.Email.Trim();

        // Earlier registration that never finished email verification -> can be redone
        var pending = db.Members.FirstOrDefault(x => x.Email == vm.Email && !x.IsEmailVerified);

        if (IsValid("Email") && pending == null && db.Users.Any(u => u.Email == vm.Email))
        {
            ModelState.AddModelError("Email", "Email already registered.");
        }

        if (vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }

        if (!ModelState.IsValid) return View(vm);

        Member m;

        if (pending != null)
        {
            // Overwrite the unverified record with the newly submitted details
            m = pending;
            m.Name = vm.Name.Trim();
            m.Phone = vm.Phone;
            m.Hash = hp.HashPassword(vm.Password);

            if (vm.Photo != null)
            {
                hp.DeletePhoto(m.PhotoURL, "photos");
                m.PhotoURL = hp.SavePhoto(vm.Photo, "photos");
            }
        }
        else
        {
            m = new Member
            {
                Email = vm.Email,
                Name = vm.Name.Trim(),
                Phone = vm.Phone,
                Hash = hp.HashPassword(vm.Password),
                PhotoURL = vm.Photo != null ? hp.SavePhoto(vm.Photo, "photos") : null,
                IsEmailVerified = false,
            };

            db.Members.Add(m);
        }

        db.SaveChanges();

        if (SendOtp(m)) TempData["Info"] = "Registered successfully. An OTP has been sent to " + m.Email;
        return RedirectToAction("VerifyEmail", new { email = m.Email });
    }

    // GET: Account/VerifyEmail?email=...
    public IActionResult VerifyEmail(string? email)
    {
        var m = db.Members.FirstOrDefault(m => m.Email == email);

        if (m == null || m.IsEmailVerified)
        {
            return RedirectToAction("Login");
        }

        SetOtpExpiry(m);
        return View(new VerifyEmailVM { Email = m.Email });
    }

    // POST: Account/VerifyEmail
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyEmail(VerifyEmailVM vm)
    {
        var m = db.Members.FirstOrDefault(m => m.Email == vm.Email);

        if (m == null) return RedirectToAction("Login");

        if (m.IsEmailVerified)
        {
            TempData["Info"] = "Your email has already been verified. Please login.";
            return RedirectToAction("Login");
        }

        var t = db.Tokens.FirstOrDefault(t => t.UserId == m.Id && t.Type == TokenType.EmailVerification);

        if (IsValid("Otp"))
        {
            if (t == null || t.Expiry < DateTime.Now)
            {
                ModelState.AddModelError("Otp", "OTP has expired. Please request a new one.");
            }
            else if (!hp.VerifyPassword(t.Value, vm.Otp))
            {
                ModelState.AddModelError("Otp", "Incorrect OTP.");
            }
        }

        if (!ModelState.IsValid)
        {
            SetOtpExpiry(m);
            return View(vm);
        }

        m.IsEmailVerified = true;
        db.Tokens.Remove(t!);
        db.SaveChanges();

        RecordLogin(m, m.Email);
        await hp.SignIn(m, false);
        TempData["Info"] = $"Email verified. Welcome to CineHub, {m.Name}!";
        return Redirect("/");
    }

    // POST: Account/ResendOtp
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ResendOtp(string email)
    {
        var m = db.Members.FirstOrDefault(m => m.Email == email);

        if (m == null || m.IsEmailVerified) return RedirectToAction("Login");

        var t = db.Tokens.FirstOrDefault(t => t.UserId == m.Id && t.Type == TokenType.EmailVerification);
        var sentAt = t?.Expiry.AddMinutes(-OtpMinutes);

        if (sentAt != null && DateTime.Now < sentAt.Value.AddSeconds(OtpResendSeconds))
        {
            var wait = (int)Math.Ceiling((sentAt.Value.AddSeconds(OtpResendSeconds) - DateTime.Now).TotalSeconds);
            TempData["Info"] = $"Please wait {wait} second(s) before requesting a new OTP.";
        }
        else if (SendOtp(m))
        {
            TempData["Info"] = "A new OTP has been sent to " + m.Email;
        }

        return RedirectToAction("VerifyEmail", new { email = m.Email });
    }

    // ------------------------------------------------------------------------
    // Forgot / Reset Password (token-based, link sent by email)
    // ------------------------------------------------------------------------

    // GET: Account/ForgotPassword
    public IActionResult ForgotPassword()
    {
        return View();
    }

    // POST: Account/ForgotPassword
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ForgotPassword(ForgotPasswordVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var u = db.Users.FirstOrDefault(u => u.Email == vm.Email.Trim());

        if (u != null && !u.IsBlocked)
        {
            // Only one active reset link per user
            db.Tokens.RemoveRange(db.Tokens.Where(t => t.UserId == u.Id && t.Type == TokenType.PasswordReset));

            // Random token in the link; only its SHA-256 hash is stored
            var token = hp.RandomToken();
            var expiry = DateTime.Now.AddMinutes(ResetLinkMinutes);

            db.Tokens.Add(new Token
            {
                UserId = u.Id,
                Type = TokenType.PasswordReset,
                Value = Sha256(token),
                Expiry = expiry,
            });
            db.SaveChanges();

            var url = Url.Action("ResetPassword", "Account", new { token }, Request.Scheme)!;
            var link = WebUtility.HtmlEncode(url);

            var body = $"""
                <p>We received a request to reset the password of your CineHub account.</p>
                <p>
                    <a href="{link}" style="display:inline-block;padding:10px 20px;background:#dc3545;color:#fff;text-decoration:none;border-radius:6px">
                        Reset Password
                    </a>
                </p>
                <p>This link will expire on <b>{expiry:dd MMM yyyy, h:mm tt}</b> ({ResetLinkMinutes} minutes).</p>
                <p>If you did not request a password reset, please ignore this email.</p>
                """;

            SendEmail(u, "CineHub - Reset Your Password", body, "Reset link: " + url);
        }

        // Same message whether the email exists or not (prevent account enumeration)
        TempData["Info"] ??= "If the email is registered, a password reset link has been sent. Please check your inbox (and spam box).";
        return RedirectToAction("ForgotPassword");
    }

    // GET: Account/ResetPassword?token=...
    public IActionResult ResetPassword(string? token)
    {
        if (FindResetToken(token) == null)
        {
            TempData["Info"] = "The password reset link is invalid or has expired. Please request a new one.";
            return RedirectToAction("ForgotPassword");
        }

        return View(new ResetPasswordVM { Token = token! });
    }

    // POST: Account/ResetPassword
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ResetPassword(ResetPasswordVM vm)
    {
        var t = FindResetToken(vm.Token);

        if (t == null)
        {
            TempData["Info"] = "The password reset link is invalid or has expired. Please request a new one.";
            return RedirectToAction("ForgotPassword");
        }

        // New password must differ from the current one (same rule as Change Password)
        if (IsValid("NewPassword") && hp.VerifyPassword(t.User.Hash, vm.NewPassword))
        {
            ModelState.AddModelError("NewPassword", "New password must be different from your current password.");
        }

        if (!ModelState.IsValid) return View(vm);

        var u = t.User;
        u.Hash = hp.HashPassword(vm.NewPassword);
        u.FailedLoginCount = 0;
        u.LockoutEnd = null;

        // Clicking the emailed link also proves the member owns the email
        if (u is Member m) m.IsEmailVerified = true;

        db.Tokens.Remove(t);
        db.SaveChanges();

        TempData["Info"] = "Password has been reset. Please login with your new password.";
        return RedirectToAction("Login");
    }

    // ------------------------------------------------------------------------
    // Change Password / Profile (logged-in users)
    // ------------------------------------------------------------------------

    // GET: Account/ChangePassword
    [Authorize]
    public IActionResult ChangePassword()
    {
        return View();
    }

    // POST: Account/ChangePassword
    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ChangePassword(ChangePasswordVM vm)
    {
        var u = CurrentUser();
        if (u == null) return RedirectToAction("Login");

        if (IsValid("Current") && !hp.VerifyPassword(u.Hash, vm.Current))
        {
            ModelState.AddModelError("Current", "Current password is incorrect.");
        }

        if (IsValid("NewPassword") && vm.NewPassword == vm.Current)
        {
            ModelState.AddModelError("NewPassword", "New password must be different from the current password.");
        }

        if (!ModelState.IsValid) return View(vm);

        u.Hash = hp.HashPassword(vm.NewPassword);
        db.SaveChanges();

        TempData["Info"] = "Password updated.";
        return RedirectToAction("ChangePassword");
    }

    // GET: Account/Profile
    [Authorize]
    public IActionResult Profile()
    {
        var u = CurrentUser();
        if (u == null) return RedirectToAction("Login");

        var vm = new ProfileVM
        {
            Email = u.Email,
            Name = u.Name,
            Phone = u.Phone,
            PhotoURL = u.PhotoURL,
        };

        ViewBag.History = RecentLogins(u);
        return View(vm);
    }

    // POST: Account/Profile
    [Authorize]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileVM vm)
    {
        var u = CurrentUser();
        if (u == null) return RedirectToAction("Login");

        if (vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }

        if (!ModelState.IsValid)
        {
            // Not posted by the form -> repopulate
            vm.Email = u.Email;
            vm.PhotoURL = u.PhotoURL;
            ViewBag.History = RecentLogins(u);
            return View(vm);
        }

        u.Name = vm.Name.Trim();
        u.Phone = vm.Phone;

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

        // Sign in again so the name shown in the navbar (claim) is refreshed
        var auth = await HttpContext.AuthenticateAsync();
        await hp.SignIn(u, auth.Properties?.IsPersistent ?? false);

        TempData["Info"] = "Profile updated.";
        return RedirectToAction("Profile");
    }

    // ------------------------------------------------------------------------
    // Private helpers
    // ------------------------------------------------------------------------

    private bool IsValid(string key)
    {
        return ModelState.GetFieldValidationState(key) == ModelValidationState.Valid;
    }

    // Save one row of the login history. success = reason is null.
    private void RecordLogin(User? u, string typedEmail, string? reason = null)
    {
        var email = (typedEmail ?? "").Trim();
        if (email.Length > 100) email = email[..100];   // column size

        db.LoginHistories.Add(new LoginHistory
        {
            UserId = u?.Id,
            Email = email,
            Success = reason == null,
            Reason = reason,
            IpAddress = ClientInfo.Ip(HttpContext),
            Device = ClientInfo.Device(HttpContext),
        });
        db.SaveChanges();
    }

    private List<LoginHistory> RecentLogins(User u)
    {
        return db.LoginHistories.Where(h => h.UserId == u.Id).OrderByDescending(h => h.Id).Take(10).ToList();
    }

    private User? CurrentUser()
    {
        var id = hp.GetUserId();
        return db.Users.FirstOrDefault(u => u.Id == id);
    }

    private static string LockoutMessage(DateTime end)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((end - DateTime.Now).TotalMinutes));
        return $"Too many failed login attempts. Your account is locked for {minutes} minute(s) (until {end:h:mm:ss tt}).";
    }

    private static string Sha256(string s)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    }

    private Token? FindResetToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;

        var hash = Sha256(token);
        var t = db.Tokens.FirstOrDefault(t => t.Value == hash && t.Type == TokenType.PasswordReset);
        if (t == null || t.Expiry < DateTime.Now) return null;

        db.Entry(t).Reference(t => t.User).Load();
        return t.User.IsBlocked ? null : t;
    }

    // Pass the OTP expiry time to the view (for the countdown)
    private void SetOtpExpiry(Member m)
    {
        ViewBag.OtpExpiry = db.Tokens
                              .Where(t => t.UserId == m.Id && t.Type == TokenType.EmailVerification)
                              .Select(t => (DateTime?)t.Expiry)
                              .FirstOrDefault();
    }

    // Generate a new OTP (old one replaced), store its hash and email it
    private bool SendOtp(Member m)
    {
        db.Tokens.RemoveRange(db.Tokens.Where(t => t.UserId == m.Id && t.Type == TokenType.EmailVerification));

        var otp = hp.RandomOtp();
        var expiry = DateTime.Now.AddMinutes(OtpMinutes);

        db.Tokens.Add(new Token
        {
            UserId = m.Id,
            Type = TokenType.EmailVerification,
            Value = hp.HashPassword(otp),   // OTP is hashed like a password
            Expiry = expiry,
        });
        db.SaveChanges();

        var body = $"""
            <p>Thank you for registering with CineHub. Your email verification code is:</p>
            <p style="font-size:32px;font-weight:bold;letter-spacing:8px;color:#dc3545">{otp}</p>
            <p>This code will expire on <b>{expiry:dd MMM yyyy, h:mm tt}</b> ({OtpMinutes} minutes).</p>
            <p>If you did not register for a CineHub account, please ignore this email.</p>
            """;

        return SendEmail(m, "CineHub - Verify Your Email", body, "OTP: " + otp);
    }

    // Build the HTML email (user photo embedded with a content id) and send it.
    // If SMTP is not configured, Development mode shows devInfo in the flash
    // message so the flow can still be tested.
    private bool SendEmail(User u, string subject, string content, string devInfo)
    {
        using var mail = new MailMessage();
        mail.To.Add(new MailAddress(u.Email, u.Name));
        mail.Subject = subject;
        mail.IsBodyHtml = true;

        var photoHtml = "";
        if (!string.IsNullOrEmpty(u.PhotoURL))
        {
            var path = Path.Combine(en.WebRootPath, "photos", u.PhotoURL);
            if (System.IO.File.Exists(path))
            {
                var att = new Attachment(path);
                att.ContentId = "photo";
                mail.Attachments.Add(att);
                photoHtml = """<img src="cid:photo" width="80" height="80" style="border-radius:50%;display:block;margin-bottom:12px">""";
            }
        }

        mail.Body = $"""
            <div style="font-family:Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #ddd;border-radius:8px;overflow:hidden">
                <div style="background:#212529;color:#fff;padding:16px 24px;font-size:20px;font-weight:bold">
                    🎬 CineHub
                </div>
                <div style="padding:24px">
                    {photoHtml}
                    <p>Dear {WebUtility.HtmlEncode(u.Name)},</p>
                    {content}
                    <p>Regards,<br>CineHub Cinema</p>
                </div>
                <div style="background:#f1f1f1;color:#777;padding:12px 24px;font-size:12px">
                    Sent on {DateTime.Now:dddd, dd MMMM yyyy, h:mm tt}. This is an automated email, please do not reply.
                </div>
            </div>
            """;

        try
        {
            hp.SendEmail(mail);
            return true;
        }
        catch (Exception ex)
        {
            if (en.IsDevelopment())
            {
                // Shown in a box that does NOT auto-hide (see _Layout.cshtml)
                TempData["DevInfo"] = $"Email could not be sent ({ex.Message}). {devInfo}";
            }
            else
            {
                TempData["Info"] = "Unable to send email at the moment. Please try again later.";
            }
            return false;
        }
    }
}
