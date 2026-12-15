using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 4: Cinema and Hall Management — view models (PIC: Erica Wong Xiao Yun)
// ============================================================================

public static class MalaysiaStates
{
    public static readonly string[] All =
    [
        "Johor", "Kedah", "Kelantan", "Klang Valley", "Kuala Lumpur", "Labuan", "Melaka", "Negeri Sembilan", "Pahang",
        "Penang", "Perak", "Perlis", "Putrajaya", "Sabah", "Sarawak", "Selangor", "Terengganu",
    ];
}

// Regions (groups of states) for the "Regions" dropdown on the movie detail page
public static class MalaysiaRegions
{
    // Always listed in the dropdown. Other regions ("Kuala Lumpur", "East Coast")
    // are added only when a cinema in that region screens the movie.
    public static readonly string[] All = ["East Malaysia", "Klang Valley", "Northern", "Southern"];

    public static string Of(string state) => state switch
    {
        "Sabah" or "Sarawak" or "Labuan" => "East Malaysia",
        "Penang" or "Perak" or "Kedah" or "Perlis" => "Northern",
        "Johor" or "Melaka" or "Negeri Sembilan" => "Southern",
        "Kelantan" or "Terengganu" or "Pahang" => "East Coast",
        "Klang Valley" or "Selangor" or "Putrajaya" => "Klang Valley",
        _ => state,            // e.g. "Kuala Lumpur" is its own region
    };

    // Regions that actually have cinemas, A-Z (used by every region filter / grouping)
    public static List<string> For(IEnumerable<string> states) =>
        states.Select(Of).Distinct().Order().ToList();
}

public class CinemaVM
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Remote("CheckName", "Cinema", AdditionalFields = nameof(Id), ErrorMessage = "Cinema name already exists.")]
    public string Name { get; set; } = "";

    [Required, StringLength(200)]
    public string Address { get; set; } = "";

    [Required(ErrorMessage = "Please select a state.")]
    public string State { get; set; } = "";

    [StringLength(15)]
    [RegularExpression(@"^0\d{8,10}$", ErrorMessage = "Invalid phone number (e.g. 0341234567).")]
    public string? Phone { get; set; }
}

public class HallVM
{
    public int Id { get; set; }

    public int CinemaId { get; set; }

    [Required, StringLength(30)]
    [Display(Name = "Hall Name")]
    public string Name { get; set; } = "";

    [Required]
    [Range(1, 26, ErrorMessage = "Rows must be between 1 and 26 (A to Z).")]
    public int? Rows { get; set; }

    [Required]
    [Range(1, 30, ErrorMessage = "Seats per row must be between 1 and 30.")]
    [Display(Name = "Seats per Row")]
    public int? Columns { get; set; }

    // Create only: seat layout preset (back rows)
    [Range(0, 26)]
    [Display(Name = "Premium Rows")]
    public int PremiumRows { get; set; }

    [Range(0, 26)]
    [Display(Name = "Couple Rows")]
    public int CoupleRows { get; set; }

    // Display only
    public string? CinemaName { get; set; }
    public bool HasShowtimes { get; set; }
}

public class SeatCategoryVM
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    [Remote("CheckCategory", "Cinema", AdditionalFields = nameof(Id), ErrorMessage = "Category name already exists.")]
    public string Name { get; set; } = "";

    [Required]
    [Range(1, 500, ErrorMessage = "Price must be between RM 1 and RM 500.")]
    [Display(Name = "Default Price (RM)")]
    public decimal? DefaultPrice { get; set; }

    [Required]
    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Invalid colour.")]
    [Display(Name = "Seat Colour")]
    public string Color { get; set; } = "#0d6efd";
}

// Seat editor (AJAX JSON) — one changed seat
public class SeatUpdate
{
    public int Id { get; set; }
    public int SeatCategoryId { get; set; }
    public bool IsActive { get; set; }
}

// Public cinema page: movies + showtimes of ONE cinema (next 7 days)
public class CinemaShowtimesVM
{
    public Cinema Cinema { get; set; } = null!;
    public List<string> Halls { get; set; } = [];
    public List<Showtime> Showtimes { get; set; } = [];
    public Dictionary<int, int> SeatsLeft { get; set; } = [];   // showtime id -> seats left
    public Dictionary<int, int> Capacity { get; set; } = [];    // hall id -> active seats
}
