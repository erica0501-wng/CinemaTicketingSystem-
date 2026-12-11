using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Models;

public static class BookingQueries
{
    public static IQueryable<Booking> Details(this IQueryable<Booking> query) =>
        query.Include(b => b.Member)
             .Include(b => b.Showtime).ThenInclude(s => s.Movie)
             .Include(b => b.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
             .Include(b => b.Tickets).ThenInclude(t => t.Seat).ThenInclude(s => s.SeatCategory);

    public static bool CanCancel(this Booking booking) =>
        booking.Status == BookingStatus.Paid && booking.Showtime.StartTime > DateTime.Now &&
        booking.Tickets.All(t => t.CheckedInAt == null);

    public static int CancelPaid(this DB db, int id, int? memberId = null)
    {
        var now = DateTime.Now;
        return db.Bookings.Where(b => b.Id == id && (memberId == null || b.MemberId == memberId) &&
            b.Status == BookingStatus.Paid && b.Showtime.StartTime > now && b.Tickets.All(t => t.CheckedInAt == null))
            .ExecuteUpdate(set => set.SetProperty(b => b.Status, BookingStatus.Cancelled)
                .SetProperty(b => b.CancelledAt, now));
    }
}
