using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace CinemaTicketingSystem.Services;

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
        var booking = db.Bookings.AsNoTracking().Details().Single(b => b.Id == id);
        SendTicketEmail(booking);
    }

    private bool SendTicketEmail(Booking booking)
    {
        if (booking.Status != BookingStatus.Paid || !booking.Tickets.Any(t => t.QrCode != null)) return false;
        return TrySend(booking.Id, "e-ticket email", () =>
        {
            using var email = CreateTicketEmail(booking);
            helper.SendEmail(email);
        });
    }

    private static MailMessage CreateTicketEmail(Booking booking)
    {
        var showtime = booking.Showtime;
        string Encode(string value) => WebUtility.HtmlEncode(value);
        var email = new MailMessage { Subject = $"CineHub e-tickets - Booking #{booking.Id}" };
        email.To.Add(new MailAddress(booking.Member.Email, booking.Member.Name));
        email.Body = $"CineHub booking #{booking.Id} is paid. {showtime.Movie.Title}, {showtime.Hall.Cinema.Name}, " +
            $"{showtime.Hall.Name}, {showtime.StartTime:dd MMM yyyy, h:mm tt}. Show the attached QR ticket for each seat.";
        var tickets = new StringBuilder();
        var images = new List<(int TicketId, byte[] Png)>();
        foreach (var ticket in booking.Tickets.OrderBy(t => t.Seat.Row).ThenBy(t => t.Seat.Number))
        {
            if (ticket.QrCode is not Guid code) continue;
            var seat = Encode(ticket.Seat.Code);
            tickets.Append($"""
                <div style="border:1px solid #ddd;border-radius:8px;margin:16px 0;padding:16px">
                  <strong>Seat {seat}</strong> &middot; {Encode(ticket.Seat.SeatCategory.Name)} &middot; RM {ticket.Price:N2}
                  <br><img src="cid:ticket-{ticket.Id}" width="180" height="180" style="display:block" alt="QR ticket for seat {seat}">
                </div>
                """);
            var png = QrImage(code);
            images.Add((ticket.Id, png));
            email.Attachments.Add(new Attachment(new MemoryStream(png), $"Seat-{ticket.Seat.Code}.png", MediaTypeNames.Image.Png));
        }

        var html = $"""
            <div style="font-family:Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #ddd;border-radius:8px;overflow:hidden">
              <div style="background:#212529;color:#fff;padding:16px 24px;font-size:20px;font-weight:bold">CineHub</div>
              <div style="padding:24px">
                <p>Dear {Encode(booking.Member.Name)},</p>
                <h1 style="font-size:24px;margin-bottom:8px">{Encode(showtime.Movie.Title)}</h1>
                <p><strong>Booking #{booking.Id}</strong> &middot; Paid</p>
                <p>{Encode(showtime.Hall.Cinema.Name)} &middot; {Encode(showtime.Hall.Name)}<br>
                   {showtime.StartTime:ddd, dd MMM yyyy, h:mm tt}</p>
                <p><strong>Total paid:</strong> RM {booking.TotalAmount:N2}</p>
                <p>Show one QR per seat at the entrance. Each QR is also attached as an image.</p>
                {tickets}
              </div>
            </div>
            """;
        var view = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html);
        foreach (var image in images)
        {
            view.LinkedResources.Add(new LinkedResource(new MemoryStream(image.Png), MediaTypeNames.Image.Png)
            {
                ContentId = $"ticket-{image.TicketId}"
            });
        }
        email.AlternateViews.Add(view);
        return email;
    }

    public bool Cancelled(Booking booking) => TrySend(booking.Id, "cancellation email", () =>
    {
        using var email = new MailMessage
        {
            Subject = $"CineHub booking #{booking.Id} cancelled",
            Body = $"""
                Dear {booking.Member.Name},

                Your CineHub booking #{booking.Id} for {booking.Showtime.Movie.Title}
                on {booking.Showtime.StartTime:ddd, dd MMM yyyy, h:mm tt} has been cancelled.

                The tickets in this booking are no longer valid. No refund was issued.

                CineHub Cinema
                """
        };
        email.To.Add(new MailAddress(booking.Member.Email, booking.Member.Name));
        helper.SendEmail(email);
    });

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
