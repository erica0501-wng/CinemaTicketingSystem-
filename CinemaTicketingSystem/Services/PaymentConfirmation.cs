using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Services;

public class PaymentConfirmation(DB db, BookingMessages messages)
{
    public async Task Update(JsonElement session)
    {
        if (session.GetProperty("livemode").GetBoolean()) return;

        var sessionId = session.GetProperty("id").GetString();
        if (string.IsNullOrWhiteSpace(sessionId)) return;
        var status = session.GetProperty("status").GetString();
        var paid = status == "complete" && session.GetProperty("payment_status").GetString() == "paid";
        if (!paid && status != "expired") return;

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var payment = await db.Payments.Include(p => p.Booking).ThenInclude(b => b.Tickets)
            .SingleOrDefaultAsync(p => p.SessionId == sessionId);
        if (payment == null || payment.Status != BookingStatus.Pending ||
            payment.Booking.Status != BookingStatus.Pending) return;

        var booking = payment.Booking;
        if (session.GetProperty("client_reference_id").GetString() != booking.Id.ToString(CultureInfo.InvariantCulture) ||
            session.GetProperty("currency").GetString() != "myr" ||
            session.GetProperty("amount_total").GetInt64() != BookingPayments.MinorUnits(payment.Amount))
            return;

        payment.Status = paid ? BookingStatus.Paid : BookingStatus.Cancelled;
        booking.Status = payment.Status;
        if (paid)
        {
            booking.PaidAt = DateTime.Now;
            foreach (var ticket in booking.Tickets) ticket.QrCode = Guid.NewGuid();
        }
        else
        {
            booking.CancelledAt = DateTime.Now;
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        if (paid) messages.Confirmed(booking.Id);
    }
}
