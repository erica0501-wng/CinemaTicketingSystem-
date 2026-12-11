namespace CinemaTicketingSystem.Models;

public class SalesReport
{
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public int? CinemaId { get; init; }
    public List<ReportCinema> Cinemas { get; init; } = [];
    public List<DailySales> Daily { get; set; } = [];
    public List<LocationSales> Locations { get; set; } = [];
    public List<MonthlySales> Monthly { get; set; } = [];
    public List<MovieSales> Movies { get; set; } = [];
    public List<CustomerSales> Customers { get; set; } = [];
}

public record ReportCinema(int Id, string Name, string State);
public record DailySales(DateTime Date, int Bookings, decimal Amount);
public record LocationSales(string Name, string State, int Bookings, decimal Amount);
public record MonthlySales(DateTime Month, int Bookings, decimal Amount);
public record MovieSales(string Title, int Tickets, decimal Amount);
public record CustomerSales(string Name, string Email, int Bookings, int Cancelled, decimal Amount);
public record SalesBar(string Label, decimal Amount);
