using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using SkiaSharp;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CinemaTicketingSystem;

// ============================================================================
// Shared helper — registered as scoped service, inject with:  Helper hp
// Add NEW shared methods here; keep module-specific logic in your own controller.
// ============================================================================
public class Helper(IWebHostEnvironment en,
                    IHttpContextAccessor ct,
                    IConfiguration cf)
{
    // ------------------------------------------------------------------------
    // Photo Upload
    // ------------------------------------------------------------------------

    // Returns error message ("" = valid)
    public string ValidatePhoto(IFormFile f, int maxMB = 1)
    {
        var reType = new Regex(@"^image\/(jpeg|png)$", RegexOptions.IgnoreCase);
        var reName = new Regex(@"^.+\.(jpeg|jpg|png)$", RegexOptions.IgnoreCase);

        if (!reType.IsMatch(f.ContentType) || !reName.IsMatch(f.FileName))
        {
            return "Only JPG and PNG photo is allowed.";
        }
        else if (f.Length > maxMB * 1024 * 1024)
        {
            return $"Photo size cannot more than {maxMB}MB.";
        }

        return "";
    }

    // Save photo into wwwroot/<folder>, resized to width x height
    // (center-cropped to keep aspect ratio). Returns file name.
    // e.g. profile: SavePhoto(f, "photos")   poster: SavePhoto(f, "posters", 400, 600)
    public string SavePhoto(IFormFile f, string folder, int width = 200, int height = 200)
    {
        var file = Guid.NewGuid().ToString("n") + ".jpg";
        var path = Path.Combine(en.WebRootPath, folder, file);

        using var stream = f.OpenReadStream();
        using var src = SKImage.FromEncodedData(stream)
                        ?? throw new InvalidDataException("Invalid image file.");

        // Center crop area with the same aspect ratio as target
        float scale = Math.Max((float)width / src.Width, (float)height / src.Height);
        float w = width / scale, h = height / scale;
        float x = (src.Width - w) / 2, y = (src.Height - h) / 2;

        using var surface = SKSurface.Create(new SKImageInfo(width, height));
        surface.Canvas.Clear(SKColors.White);
        surface.Canvas.DrawImage(src,
                                 SKRect.Create(x, y, w, h),
                                 SKRect.Create(0, 0, width, height),
                                 new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var output = surface.Snapshot();
        using var data = output.Encode(SKEncodedImageFormat.Jpeg, 90);
        using var fs = File.Create(path);
        data.SaveTo(fs);

        return file;
    }

    public void DeletePhoto(string? file, string folder)
    {
        if (string.IsNullOrEmpty(file)) return;

        file = Path.GetFileName(file); // prevent path traversal
        var path = Path.Combine(en.WebRootPath, folder, file);
        File.Delete(path);
    }

    // ------------------------------------------------------------------------
    // Security Helper Functions
    // ------------------------------------------------------------------------

    private readonly PasswordHasher<object> ph = new();

    public string HashPassword(string password)
    {
        return ph.HashPassword(0, password);
    }

    public bool VerifyPassword(string hash, string password)
    {
        return ph.VerifyHashedPassword(0, hash, password)
               == PasswordVerificationResult.Success;
    }

    // Cookie-based sign in (NOT ASP.NET Core Identity)
    // Usage:  await hp.SignIn(user, rememberMe);
    public Task SignIn(User u, bool rememberMe)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new(ClaimTypes.Name, u.Email),
            new(ClaimTypes.GivenName, u.Name),
            new(ClaimTypes.Role, u.Role),
        ];

        // Profile photo shown in the navbar (see _Layout.cshtml)
        if (!string.IsNullOrEmpty(u.PhotoURL)) claims.Add(new("Photo", u.PhotoURL));

        ClaimsIdentity identity = new(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        ClaimsPrincipal principal = new(identity);

        AuthenticationProperties properties = new()
        {
            IsPersistent = rememberMe,
        };

        return ct.HttpContext!.SignInAsync(principal, properties);
    }

    // Usage:  await hp.SignOut();
    public Task SignOut()
    {
        return ct.HttpContext!.SignOutAsync();
    }

    // Id of the logged-in user (null if not logged in)
    public int? GetUserId()
    {
        var id = ct.HttpContext!.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(id, out var n) ? n : null;
    }

    public string RandomPassword(int length = 10)
    {
        const string s = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        return RandomNumberGenerator.GetString(s, length);
    }

    public string RandomToken()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    }

    public string RandomOtp(int digits = 6)
    {
        return RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, digits))
                                    .ToString().PadLeft(digits, '0');
    }

    // ------------------------------------------------------------------------
    // Email Helper Functions
    // Real SMTP password goes into User Secrets (see README) — NEVER commit it.
    // ------------------------------------------------------------------------

    public void SendEmail(MailMessage mail)
    {
        string user = cf["Smtp:User"] ?? "";
        string pass = cf["Smtp:Pass"] ?? "";
        string name = cf["Smtp:Name"] ?? "";
        string host = cf["Smtp:Host"] ?? "";
        int port = cf.GetValue<int>("Smtp:Port");

        mail.From = new MailAddress(user, name);

        using var smtp = new SmtpClient
        {
            Host = host,
            Port = port,
            EnableSsl = true,
            Credentials = new NetworkCredential(user, pass),
        };

        smtp.Send(mail);
    }

    // ------------------------------------------------------------------------
    // SMS Helper Functions (Twilio REST API — no extra package needed)
    // Real Sid / Token go into User Secrets (see README) — NEVER commit them.
    // Throws an exception if SMS cannot be sent (same as SendEmail).
    // Usage:  hp.SendSms("0123456789", "Your booking #12 is confirmed.");
    // ------------------------------------------------------------------------

    private static readonly HttpClient http = new();

    public void SendSms(string phone, string message)
    {
        string sid = cf["Sms:Sid"] ?? "";
        string token = cf["Sms:Token"] ?? "";
        string from = cf["Sms:From"] ?? "";

        if (sid == "" || token == "" || from == "" || token.StartsWith("set-"))
        {
            throw new InvalidOperationException("SMS service is not configured.");
        }

        // Malaysian local number 0123456789 -> +60123456789
        var to = phone.StartsWith('0') ? "+6" + phone : phone;

        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.twilio.com/2010-04-01/Accounts/{sid}/Messages.json");

        req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($"{sid}:{token}")));

        req.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["To"] = to,
            ["From"] = from,
            ["Body"] = message,
        });

        using var res = http.Send(req);
        if (!res.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"SMS could not be sent (HTTP {(int)res.StatusCode}).");
        }
    }

    // ------------------------------------------------------------------------
    // Misc
    // ------------------------------------------------------------------------

    // Preferred state/area chosen in the header (cookie set by /js/location.js).
    // No choice yet = Kuala Lumpur (default).   null = All States/Areas
    public const string DefaultLocation = "Kuala Lumpur";

    public string? GetLocation()
    {
        var v = ct.HttpContext!.Request.Cookies["Location"];
        if (v == null) return DefaultLocation;
        return MalaysiaStates.All.Contains(v) ? v : null;
    }

    // Absolute URL e.g. for email links:  hp.BaseUrl() + "/Account/Reset?..."
    public string BaseUrl()
    {
        var req = ct.HttpContext!.Request;
        return $"{req.Scheme}://{req.Host}";
    }
}
