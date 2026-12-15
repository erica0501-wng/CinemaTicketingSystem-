using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// DbContext
// ----------------------------------------------------------------------------
// Data annotations ONLY (no Fluent API) — as required by the assignment.
// After changing any entity:  dotnet ef migrations add <Name>  (see README.md)
// ============================================================================
public class DB(DbContextOptions options) : DbContext(options)
{
    // Security / Users (PIC: Yong Qiyuan)
    public DbSet<User> Users { get; set; }
    public DbSet<Admin> Admins { get; set; }
    public DbSet<Member> Members { get; set; }
    public DbSet<Token> Tokens { get; set; }
    public DbSet<ActivityLog> ActivityLogs { get; set; }
    public DbSet<LoginHistory> LoginHistories { get; set; }

    // Movie / Cinema / Hall / Showtime (PIC: Erica Wong Xiao Yun)
    public DbSet<Genre> Genres { get; set; }
    public DbSet<Movie> Movies { get; set; }
    public DbSet<MoviePhoto> MoviePhotos { get; set; }
    public DbSet<Cinema> Cinemas { get; set; }
    public DbSet<Hall> Halls { get; set; }
    public DbSet<SeatCategory> SeatCategories { get; set; }
    public DbSet<Seat> Seats { get; set; }
    public DbSet<Showtime> Showtimes { get; set; }
    public DbSet<ShowtimePrice> ShowtimePrices { get; set; }

    // Booking / Payment / Report (PIC: Loong Qian Xing)
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<Ticket> Tickets { get; set; }
    public DbSet<SeatHold> SeatHolds { get; set; }

    // Coming Soon movies whose release date has arrived -> Now Showing
    public void RefreshMovieStatus()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        Movies.Where(m => m.Status == MovieStatus.ComingSoon && m.ReleaseDate <= today)
              .ExecuteUpdate(s => s.SetProperty(m => m.Status, MovieStatus.NowShowing));
    }
}

// ============================================================================
// Constants (avoid typo in role / status strings)
// ============================================================================
public static class Roles
{
    public const string Admin = "Admin";
    public const string Member = "Member";
}

public static class MovieStatus
{
    public const string ComingSoon = "Coming Soon";
    public const string NowShowing = "Now Showing";
    public const string Ended = "Ended";
    public static readonly string[] All = [ComingSoon, NowShowing, Ended];
}

public static class ShowtimeStatus
{
    public const string Scheduled = "Scheduled";
    public const string Cancelled = "Cancelled";
    public const string Completed = "Completed";
    public static readonly string[] All = [Scheduled, Cancelled, Completed];

    // Display only (not stored): Scheduled showtime that has started but not ended.
    // Members can no longer book it, so it is not shown as "Scheduled" to admin.
    public const string NowPlaying = "Now Playing";
    public static readonly string[] Filters = [Scheduled, NowPlaying, Completed, Cancelled];

    public static string Display(Showtime s) =>
        s.Status == Scheduled && s.StartTime <= DateTime.Now ? NowPlaying : s.Status;
}

public static class BookingStatus
{
    public const string Pending = "Pending";     // created, waiting for payment
    public const string Paid = "Paid";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Pending, Paid, Cancelled];
}

public static class TokenType
{
    public const string PasswordReset = "PasswordReset";
    public const string EmailVerification = "EmailVerification";
}

// ============================================================================
// Users — Table-Per-Hierarchy (TPH): Admin & Member share the "Users" table,
// EF adds a "Discriminator" column ("Admin" / "Member").
// ============================================================================
[Index(nameof(Email), IsUnique = true)]
public abstract class User
{
    [Key]
    public int Id { get; set; }

    [MaxLength(100)]
    public string Email { get; set; } = "";

    [MaxLength(100)]
    public string Hash { get; set; } = "";

    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(15)]
    public string? Phone { get; set; }               // for SMS notification

    [MaxLength(100)]
    public string? PhotoURL { get; set; }            // profile photo file name

    public bool IsBlocked { get; set; }              // block / unblock account
    public int FailedLoginCount { get; set; }        // login blocking
    public DateTime? LockoutEnd { get; set; }        // login blocking
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // "Admin" or "Member" (not stored — derived from the class type)
    [NotMapped]
    public string Role => GetType().Name;

    public List<Token> Tokens { get; set; } = [];
}

public class Admin : User
{
}

public class Member : User
{
    public bool IsEmailVerified { get; set; }

    public List<Booking> Bookings { get; set; } = [];
    public List<SeatHold> SeatHolds { get; set; } = [];
}

// Password reset link / email verification OTP
public class Token
{
    [Key]
    public int Id { get; set; }

    [MaxLength(100)]
    public string Value { get; set; } = "";          // random token or OTP

    [MaxLength(30)]
    public string Type { get; set; } = "";           // TokenType.*

    public DateTime Expiry { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;
}

// ============================================================================
// Movie
// ============================================================================
public class Genre
{
    [Key]
    public int Id { get; set; }

    [MaxLength(30)]
    public string Name { get; set; } = "";

    public List<Movie> Movies { get; set; } = [];
}

public class Movie
{
    [Key]
    public int Id { get; set; }

    [MaxLength(100)]
    public string Title { get; set; } = "";

    [MaxLength(2000)]
    public string Description { get; set; } = "";

    public int DurationMinutes { get; set; }

    [MaxLength(10)]
    public string Classification { get; set; } = "";  // U, P13, 18, ...

    [MaxLength(30)]
    public string Language { get; set; } = "";

    public DateOnly ReleaseDate { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = MovieStatus.ComingSoon;

    [MaxLength(100)]
    public string? PosterURL { get; set; }           // main poster file name

    public int GenreId { get; set; }
    public Genre Genre { get; set; } = null!;

    public List<MoviePhoto> Photos { get; set; } = [];
    public List<Showtime> Showtimes { get; set; } = [];
}

// Multiple photos per movie
public class MoviePhoto
{
    [Key]
    public int Id { get; set; }

    [MaxLength(100)]
    public string PhotoURL { get; set; } = "";

    public int MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
}

// ============================================================================
// Cinema / Hall / Seat
// ============================================================================
public class Cinema
{
    [Key]
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(200)]
    public string Address { get; set; } = "";

    [MaxLength(50)]
    public string State { get; set; } = "";

    [MaxLength(15)]
    public string? Phone { get; set; }

    public List<Hall> Halls { get; set; } = [];
}

public class Hall
{
    [Key]
    public int Id { get; set; }

    [MaxLength(30)]
    public string Name { get; set; } = "";           // e.g. Hall 1

    public int Rows { get; set; }
    public int Columns { get; set; }

    public int CinemaId { get; set; }
    public Cinema Cinema { get; set; } = null!;

    public List<Seat> Seats { get; set; } = [];
    public List<Showtime> Showtimes { get; set; } = [];
}

public class SeatCategory
{
    [Key]
    public int Id { get; set; }

    [MaxLength(30)]
    public string Name { get; set; } = "";           // Standard, Premium, Couple

    [Precision(8, 2)]
    public decimal DefaultPrice { get; set; }        // suggested price for new showtime

    [MaxLength(10)]
    public string Color { get; set; } = "#6c757d";   // colour in seat map

    public List<Seat> Seats { get; set; } = [];
}

[Index(nameof(HallId), nameof(Row), nameof(Number), IsUnique = true)]
public class Seat
{
    [Key]
    public int Id { get; set; }

    [MaxLength(2)]
    public string Row { get; set; } = "";            // A, B, C ...

    public int Number { get; set; }                  // 1, 2, 3 ...

    public bool IsActive { get; set; } = true;       // false = disabled seat

    [NotMapped]
    public string Code => $"{Row}{Number}";          // A1, A2 ...

    public int HallId { get; set; }
    public Hall Hall { get; set; } = null!;

    public int SeatCategoryId { get; set; }
    public SeatCategory SeatCategory { get; set; } = null!;
}

// ============================================================================
// Showtime
// ============================================================================
public class Showtime
{
    [Key]
    public int Id { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = ShowtimeStatus.Scheduled;

    public int MovieId { get; set; }
    public Movie Movie { get; set; } = null!;

    public int HallId { get; set; }
    public Hall Hall { get; set; } = null!;

    public List<ShowtimePrice> Prices { get; set; } = [];
    public List<Booking> Bookings { get; set; } = [];
    public List<SeatHold> SeatHolds { get; set; } = [];
}

// Ticket price by seat category for a specific showtime
[Index(nameof(ShowtimeId), nameof(SeatCategoryId), IsUnique = true)]
public class ShowtimePrice
{
    [Key]
    public int Id { get; set; }

    [Precision(8, 2)]
    public decimal Price { get; set; }

    public int ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;

    public int SeatCategoryId { get; set; }
    public SeatCategory SeatCategory { get; set; } = null!;
}

// ============================================================================
// Booking / Ticket / Seat Hold
// ============================================================================
public class Booking
{
    [Key]
    public int Id { get; set; }

    public DateTime BookingTime { get; set; } = DateTime.Now;

    [Precision(10, 2)]
    public decimal TotalAmount { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = BookingStatus.Pending;

    public DateTime? PaidAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;

    public int ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;

    public List<Ticket> Tickets { get; set; } = [];
    public Payment? Payment { get; set; }
}

[Index(nameof(SessionId), IsUnique = true)]
public class Payment
{
    [Key]
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;

    [MaxLength(200)]
    public string? SessionId { get; set; }
    public DateTime? ExpiresAt { get; set; }

    [Precision(10, 2)]
    public decimal Amount { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = BookingStatus.Pending;
}

// One ticket = one seat in a booking
[Index(nameof(QrCode), IsUnique = true)]
public class Ticket
{
    [Key]
    public int Id { get; set; }

    [Precision(8, 2)]
    public decimal Price { get; set; }

    public Guid? QrCode { get; set; }

    public DateTime? CheckedInAt { get; set; }       // QR ticket verification

    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;

    // Restrict: avoid SQL Server "multiple cascade paths" (Hall -> Seat / Hall -> Showtime)
    public int SeatId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Seat Seat { get; set; } = null!;
}

// Temporary seat reservation while member is checking out
[Index(nameof(ShowtimeId), nameof(SeatId), IsUnique = true)]
public class SeatHold
{
    [Key]
    public int Id { get; set; }

    public DateTime ExpiresAt { get; set; }

    public int ShowtimeId { get; set; }
    public Showtime Showtime { get; set; } = null!;

    // Restrict: avoid SQL Server "multiple cascade paths"
    public int SeatId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Seat Seat { get; set; } = null!;

    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
}
