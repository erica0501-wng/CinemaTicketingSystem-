using System.ComponentModel.DataAnnotations;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 2: Admin activity log — who did what to which account, and when.
// Names are copied into the row (a snapshot) and there are no foreign keys, so
// the history stays readable after the admin / target account is deleted.
// ============================================================================
public static class LogAction
{
    public const string Created   = "Created";
    public const string Updated   = "Updated";
    public const string Blocked   = "Blocked";
    public const string Unblocked = "Unblocked";
    public const string Deleted   = "Deleted";
    public static readonly string[] All = [Created, Updated, Blocked, Unblocked, Deleted];
}

public class ActivityLog
{
    [Key]
    public int Id { get; set; }

    public DateTime Time { get; set; } = DateTime.Now;

    public int? AdminId { get; set; }                // who did it (no FK)

    [MaxLength(100)]
    public string AdminName { get; set; } = "";

    [MaxLength(20)]
    public string Action { get; set; } = "";         // LogAction.*

    public int? TargetId { get; set; }               // which account (no FK)

    [MaxLength(100)]
    public string TargetName { get; set; } = "";

    [MaxLength(10)]
    public string TargetRole { get; set; } = "";     // Admin / Member

    [MaxLength(300)]
    public string? Details { get; set; }             // e.g. "Name: Bob -> Bobby; Phone changed"
}
