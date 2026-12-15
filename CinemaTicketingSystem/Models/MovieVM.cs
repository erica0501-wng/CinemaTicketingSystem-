using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 3: Movie Management — view models (PIC: Erica Wong Xiao Yun)
// ============================================================================

// Movie rating (LPF film classification)
public static class MovieRating
{
    public const string U = "U";
    public const string P13 = "P13";
    public const string R18 = "18";
    public static readonly string[] All = [U, P13, R18];
}

public class MovieVM
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Remote("CheckTitle", "Movie", AdditionalFields = nameof(Id), ErrorMessage = "Movie title already exists.")]
    public string Title { get; set; } = "";

    [Required, StringLength(2000, MinimumLength = 10)]
    public string Description { get; set; } = "";

    [Required(ErrorMessage = "Please select a genre.")]
    [Display(Name = "Genre")]
    public int? GenreId { get; set; }

    [Required]
    [Range(30, 300, ErrorMessage = "Duration must be between 30 and 300 minutes.")]
    [Display(Name = "Duration (minutes)")]
    public int? DurationMinutes { get; set; }

    [Required(ErrorMessage = "Please select a rating.")]
    [RegularExpression("^(U|P13|18)$", ErrorMessage = "Invalid rating.")]
    [Display(Name = "Rating")]
    public string Classification { get; set; } = "";

    [Required, StringLength(30)]
    public string Language { get; set; } = "";

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Release Date")]
    public DateOnly? ReleaseDate { get; set; }

    [Required]
    [RegularExpression("^(Coming Soon|Now Showing|Ended)$", ErrorMessage = "Invalid status.")]
    public string Status { get; set; } = MovieStatus.ComingSoon;

    // Cropped / rotated poster produced by the browser (see movie-form.js)
    [Display(Name = "Poster")]
    public IFormFile? Poster { get; set; }

    [Display(Name = "Remove current poster")]
    public bool RemovePoster { get; set; }

    // Multiple photos (drag-and-drop)
    [Display(Name = "Movie Photos")]
    public List<IFormFile> Photos { get; set; } = [];

    // Display only (Edit) — repopulated from database on POST
    public string? PosterURL { get; set; }
    public List<MoviePhoto> ExistingPhotos { get; set; } = [];
}

// Homepage: showtime carousel + Top 6 ranking
public class HomeVM
{
    public List<Movie> NowShowing { get; set; } = [];
    public List<Movie> ComingSoon { get; set; } = [];
    public List<TopMovie> Top6 { get; set; } = [];
}

public class TopMovie
{
    public Movie Movie { get; set; } = null!;
    public int Tickets { get; set; }          // tickets sold (not cancelled)
    public int Showtimes { get; set; }        // upcoming showtimes
}

// Short display text for movie cards
public static class MovieText
{
    // 103 -> "1 hr 43 mins"
    public static string Duration(int minutes)
    {
        int h = minutes / 60, m = minutes % 60;
        return h == 0 ? $"{m} mins" : m == 0 ? $"{h} hr" : $"{h} hr {m} mins";
    }

    // English -> ENG, Malay -> BM ...
    public static string Language(string language) => language switch
    {
        "English"   => "ENG",
        "Malay"     => "BM",
        "Mandarin"  => "CHI",
        "Cantonese" => "CAN",
        "Tamil"     => "TAM",
        "Korean"    => "KOR",
        "Japanese"  => "JPN",
        _           => language.Length <= 3 ? language.ToUpper() : language[..3].ToUpper(),
    };
}

// Seat counts for a list of showtimes (Movie/Detail, Cinema/List)
public static class SeatCount
{
    // Hall id -> number of active seats
    public static Dictionary<int, int> Capacity(DB db, List<Showtime> showtimes)
    {
        var hallIds = showtimes.Select(s => s.HallId).Distinct().ToList();

        return db.Seats
                 .Where(s => hallIds.Contains(s.HallId) && s.IsActive)
                 .GroupBy(s => s.HallId)
                 .Select(g => new { g.Key, Count = g.Count() })
                 .ToDictionary(x => x.Key, x => x.Count);
    }

    // Showtime id -> number of seats still available (not booked, not held)
    public static Dictionary<int, int> Left(DB db, List<Showtime> showtimes)
    {
        var ids = showtimes.Select(s => s.Id).ToList();
        var now = DateTime.Now;
        var seats = Capacity(db, showtimes);

        var taken = db.Tickets
                      .Where(t => ids.Contains(t.Booking.ShowtimeId) && t.Booking.Status != BookingStatus.Cancelled)
                      .GroupBy(t => t.Booking.ShowtimeId)
                      .Select(g => new { g.Key, Count = g.Count() })
                      .ToDictionary(x => x.Key, x => x.Count);

        var held = db.SeatHolds
                     .Where(h => ids.Contains(h.ShowtimeId) && h.ExpiresAt > now)
                     .GroupBy(h => h.ShowtimeId)
                     .Select(g => new { g.Key, Count = g.Count() })
                     .ToDictionary(x => x.Key, x => x.Count);

        return showtimes.ToDictionary(
            s => s.Id,
            s => seats.GetValueOrDefault(s.HallId) - taken.GetValueOrDefault(s.Id) - held.GetValueOrDefault(s.Id));
    }

    // Tile colour: ok = Available, fast = Selling fast (<= 30% left), sold = Sold out
    public static string Availability(int left, int capacity) =>
        left <= 0 ? "sold" : capacity > 0 && left <= capacity * 0.3 ? "fast" : "ok";
}

// Seat map of ONE showtime (read-only). Used by Movie/Seats and Showtime/Detail.
public class SeatMapVM
{
    public Showtime Showtime { get; set; } = null!;
    public List<Seat> Seats { get; set; } = [];
    public HashSet<int> Booked { get; set; } = [];
    public HashSet<int> Held { get; set; } = [];
    public Dictionary<int, decimal> Prices { get; set; } = [];   // SeatCategoryId -> price

    public int Available => Seats.Count(s => s.IsActive && !Booked.Contains(s.Id) && !Held.Contains(s.Id));

    public static SeatMapVM Build(DB db, Showtime s)
    {
        var now = DateTime.Now;

        return new()
        {
            Showtime = s,
            Seats = db.Seats.Include(x => x.SeatCategory)
                            .Where(x => x.HallId == s.HallId)
                            .OrderBy(x => x.Row).ThenBy(x => x.Number)
                            .ToList(),
            // Booked = ticket in a booking that is not cancelled (Pending or Paid)
            Booked = db.Tickets.Where(t => t.Booking.ShowtimeId == s.Id && t.Booking.Status != BookingStatus.Cancelled)
                               .Select(t => t.SeatId)
                               .ToHashSet(),
            // Held = temporarily reserved by a member who is checking out
            Held = db.SeatHolds.Where(h => h.ShowtimeId == s.Id && h.ExpiresAt > now)
                               .Select(h => h.SeatId)
                               .ToHashSet(),
            Prices = db.ShowtimePrices.Where(p => p.ShowtimeId == s.Id)
                                      .ToDictionary(p => p.SeatCategoryId, p => p.Price),
        };
    }
}

// Bootstrap badge colour for status values
public static class Badge
{
    public static string Movie(string status) => status switch
    {
        MovieStatus.NowShowing => "text-bg-success",
        MovieStatus.ComingSoon => "text-bg-info",
        _                      => "text-bg-secondary",
    };

    public static string Showtime(string status) => status switch
    {
        ShowtimeStatus.Scheduled  => "text-bg-primary",
        ShowtimeStatus.NowPlaying => "text-bg-success",
        ShowtimeStatus.Completed  => "text-bg-secondary",
        _                        => "text-bg-danger",
    };

    public static string Booking(string status) => status switch
    {
        BookingStatus.Paid    => "text-bg-success",
        BookingStatus.Pending => "text-bg-warning",
        _                     => "text-bg-danger",
    };

    public static string Rating(string rating) => rating switch
    {
        MovieRating.U   => "text-bg-success",
        MovieRating.P13 => "text-bg-warning",
        _               => "text-bg-danger",
    };
}

// Sortable column header for AJAX tables (Erica's modules)
//   @SortHeader.Th(sort, dir, "title", "Title")
public static class SortHeader
{
    public static IHtmlContent Th(string? sort, string? dir, string key, string text, string css = "")
    {
        var active = sort == key;
        var next = active && dir == "asc" ? "desc" : "asc";
        var icon = !active ? "bi-arrow-down-up text-body-tertiary" : dir == "asc" ? "bi-sort-up" : "bi-sort-down";

        return new HtmlString(
            $"<th class=\"{css}\"><a href=\"#\" class=\"link-body-emphasis text-decoration-none text-nowrap\" " +
            $"data-sort=\"{key}\" data-dir=\"{next}\">{text} <i class=\"bi {icon}\"></i></a></th>");
    }
}
