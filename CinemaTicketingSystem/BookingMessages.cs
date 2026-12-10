using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace CinemaTicketingSystem;

public class BookingMessages(DB db, Helper helper, ILogger<BookingMessages> logger)
{
    public static byte[] QrImage(Guid code)
    {
        using var data = QRCodeGenerator.GenerateQrCode(code.ToString("D"), QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(data);
        return qr.GetGraphic(8);
    }

    public void Confirmed(int id)
    {
        var booking = db.Bookings.AsNoTracking().Include(b => b.Member)
            .Include(b => b.Showtime).ThenInclude(s => s.Movie)
            .Include(b => b.Showtime).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(b => b.Tickets).ThenInclude(t => t.Seat).Single(b => b.Id == id);
        if (booking.Member.Phone is string phone && !string.IsNullOrWhiteSpace(phone))
            TrySend(id, "confirmation SMS", () => helper.SendSms(phone,
                $"CineHub booking #{id} confirmed. {booking.Showtime.Movie.Title}, {booking.Showtime.StartTime:g}."));

        TrySend(id, "e-ticket email", () =>
        {
            using var email = new MailMessage
            {
                Subject = $"CineHub e-tickets for booking #{id}",
                IsBodyHtml = true
            };
            email.To.Add(booking.Member.Email);
            var showtime = booking.Showtime;
            email.Body = $"<h1>{WebUtility.HtmlEncode(showtime.Movie.Title)}</h1>" +
                $"<p>{WebUtility.HtmlEncode(showtime.Hall.Cinema.Name)}, {WebUtility.HtmlEncode(showtime.Hall.Name)}" +
                $"<br>{showtime.StartTime:g}</p><p>Show the attached QR code for each seat at the entrance.</p><ul>";
            foreach (var ticket in booking.Tickets)
            {
                if (ticket.QrCode is not Guid code) continue;
                email.Body += $"<li>Seat {WebUtility.HtmlEncode(ticket.Seat.Code)}: {code:D}</li>";
                email.Attachments.Add(new Attachment(new MemoryStream(QrImage(code)), $"Seat-{ticket.Seat.Code}.png", "image/png"));
            }
            email.Body += "</ul>";
            helper.SendEmail(email);
        });
    }

    public bool Cancelled(Booking booking) => booking.Member.Phone is string phone && !string.IsNullOrWhiteSpace(phone) &&
        TrySend(booking.Id, "cancellation SMS", () =>
            helper.SendSms(phone, $"CineHub booking #{booking.Id} was cancelled. No refund was issued."));

    private bool TrySend(int id, string channel, Action send)
    {
        try
        {
            send();
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Booking {BookingId} {Channel} failed", id, channel);
            return false;
        }
    }
}
