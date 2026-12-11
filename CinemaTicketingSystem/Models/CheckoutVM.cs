namespace CinemaTicketingSystem.Models;

// Checkout page (PIC: Loong Qian Xing)
public class CheckoutVM
{
    public int MemberId { get; set; }
    public Showtime Showtime { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
    public List<CheckoutLine> Lines { get; set; } = [];
    public decimal Total => Lines.Sum(l => l.Price);
}

public class CheckoutLine
{
    public Seat Seat { get; set; } = null!;
    public decimal Price { get; set; }
}
