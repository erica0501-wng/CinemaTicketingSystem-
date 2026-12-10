namespace CinemaTicketingSystem.Models;

public class SalesReport
{
    public List<DailySales> Daily { get; set; } = [];
    public List<MovieSales> Movies { get; set; } = [];
    public List<CustomerSales> Customers { get; set; } = [];
}

public record DailySales(DateTime Date, int Bookings, decimal Amount);
public record MovieSales(string Title, int Tickets, decimal Amount);
public record CustomerSales(string Name, string Email, int Bookings, int Cancelled, decimal Amount);
