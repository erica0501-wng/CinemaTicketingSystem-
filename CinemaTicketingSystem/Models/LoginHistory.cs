using System.ComponentModel.DataAnnotations;
using System.Net;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 1: Login history — every sign-in attempt (success or failure).
// UserId has no foreign key: attempts with an unknown email are kept too, and
// the history survives when an account is deleted.
// ============================================================================
public class LoginHistory
{
    [Key]
    public int Id { get; set; }

    public DateTime Time { get; set; } = DateTime.Now;

    public int? UserId { get; set; }                 // null = email does not exist

    [MaxLength(100)]
    public string Email { get; set; } = "";          // what was typed in the login form

    public bool Success { get; set; }

    [MaxLength(50)]
    public string? Reason { get; set; }              // why it failed (null when successful)

    [MaxLength(45)]
    public string IpAddress { get; set; } = "";

    [MaxLength(100)]
    public string Device { get; set; } = "";         // e.g. "Chrome on Windows"
}

// Reads the client's IP address and browser / operating system from the request
public static class ClientInfo
{
    public static string Ip(HttpContext ctx)
    {
        var ip = ctx.Connection.RemoteIpAddress;
        if (ip == null) return "Unknown";
        if (IPAddress.IsLoopback(ip)) return "localhost";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip.ToString();
    }

    public static string Device(HttpContext ctx)
    {
        var ua = ctx.Request.Headers.UserAgent.ToString();

        // Order matters: Edge and Opera also say "Chrome", Chrome also says "Safari"
        var browser = ua.Contains("Edg/")      ? "Edge"
                    : ua.Contains("OPR/")      ? "Opera"
                    : ua.Contains("Firefox/")  ? "Firefox"
                    : ua.Contains("Chrome/")   ? "Chrome"
                    : ua.Contains("Safari/")   ? "Safari"
                    : "Unknown browser";

        // Android also says "Linux", iPhone also says "Mac OS X"
        var os = ua.Contains("Windows")                          ? "Windows"
               : ua.Contains("Android")                          ? "Android"
               : ua.Contains("iPhone") || ua.Contains("iPad")    ? "iOS"
               : ua.Contains("Mac OS X")                         ? "macOS"
               : ua.Contains("Linux")                            ? "Linux"
               : "Unknown OS";

        return $"{browser} on {os}";
    }
}
