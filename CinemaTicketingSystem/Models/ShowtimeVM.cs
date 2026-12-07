using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;

namespace CinemaTicketingSystem.Models;

// ============================================================================
// Module 5: Showtime Management — view models (PIC: Erica Wong Xiao Yun)
// ============================================================================

public class ShowtimeVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Please select a movie.")]
    [Display(Name = "Movie")]
    public int? MovieId { get; set; }

    [Required(ErrorMessage = "Please select a cinema.")]
    [Display(Name = "Cinema")]
    public int? CinemaId { get; set; }

    [Required(ErrorMessage = "Please select a hall.")]
    [Display(Name = "Hall")]
    public int? HallId { get; set; }

    [Required]
    [TodayOrLater]
    [DataType(DataType.Date)]
    [Display(Name = "Date")]
    public DateOnly? Date { get; set; }

    [Required]
    [DataType(DataType.Time)]
    [Display(Name = "Start Time")]
    public TimeOnly? Time { get; set; }

    // Ticket price per seat category
    public List<ShowtimePriceVM> Prices { get; set; } = [];

    // Display only
    public bool HasBookings { get; set; }
}

public class ShowtimePriceVM
{
    public int SeatCategoryId { get; set; }

    // Display only (repopulated from database)
    public string? Name { get; set; }
    public string? Color { get; set; }

    [Required(ErrorMessage = "Price is required.")]
    [Range(1, 500, ErrorMessage = "Price must be between RM 1 and RM 500.")]
    public decimal? Price { get; set; }
}

// ----------------------------------------------------------------------------
// Custom validation: date must be today or later.
// Server side: IsValid()   Client side: data-val-todayorlater (see /js/cinema.js)
// ----------------------------------------------------------------------------
public class TodayOrLaterAttribute : ValidationAttribute, IClientModelValidator
{
    public TodayOrLaterAttribute() : base("{0} cannot be in the past.") { }

    public override bool IsValid(object? value)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        return value switch
        {
            null => true,                       // [Required] handles empty value
            DateOnly d => d >= today,
            DateTime dt => DateOnly.FromDateTime(dt) >= today,
            _ => false,
        };
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-todayorlater", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
    }
}
