using System.Data;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem;

public class BookingPayments(HttpClient http, IConfiguration config)
{
    private string? SecretKey => config["Stripe:SecretKey"]?.Trim();
    private string? SigningSecret => config["Stripe:WebhookSecret"]?.Trim();

    public string? SetupError
    {
        get
        {
            var key = SecretKey;
            if (key == null || !key.StartsWith("sk_test_", StringComparison.Ordinal) ||
                key.Contains("your_", StringComparison.OrdinalIgnoreCase) || key.Contains("..."))
                return "Set the actual Stripe Sandbox secret key in the project's User Secrets.";
            var secret = SigningSecret;
            if (secret == null || !secret.StartsWith("whsec_", StringComparison.Ordinal) ||
                secret.Contains("from_stripe", StringComparison.OrdinalIgnoreCase) || secret.Contains("..."))
                return "Set the Stripe webhook signing secret from the Stripe CLI in the project's User Secrets.";
            return null;
        }
    }

    public static int MinorUnits(decimal amount) => decimal.ToInt32(amount * 100);

    public Task<JsonElement> Start(Booking booking, string returnUrl) =>
        Send(HttpMethod.Post, "checkout/sessions", new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["expires_at"] = DateTimeOffset.UtcNow.AddMinutes(31).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["allowed_payment_method_types[0]"] = "card",
            ["client_reference_id"] = booking.Id.ToString(CultureInfo.InvariantCulture),
            ["success_url"] = returnUrl,
            ["cancel_url"] = returnUrl,
            ["line_items[0][price_data][currency]"] = "myr",
            ["line_items[0][price_data][unit_amount]"] = MinorUnits(booking.TotalAmount).ToString(CultureInfo.InvariantCulture),
            ["line_items[0][price_data][product_data][name]"] = $"CineHub booking #{booking.Id}",
            ["line_items[0][quantity]"] = "1"
        });

    public Task<JsonElement> Get(string id) =>
        Send(HttpMethod.Get, "checkout/sessions/" + Uri.EscapeDataString(id));

    public async Task<JsonElement> Close(string id)
    {
        var session = await Get(id);
        if (session.GetProperty("status").GetString() != "open") return session;
        try
        {
            return await Send(HttpMethod.Post, "checkout/sessions/" + Uri.EscapeDataString(id) + "/expire");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            // Checkout may have completed while the expiry request was in flight.
            return await Get(id);
        }
    }

    private async Task<JsonElement> Send(HttpMethod method, string path, Dictionary<string, string>? fields = null)
    {
        var key = SecretKey;
        if (key == null || !key.StartsWith("sk_test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Stripe Sandbox API key is missing.");

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Headers.Add("Stripe-Version", "2026-09-30.endive");
        if (fields != null) request.Content = new FormUrlEncodedContent(fields);
        using var response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
        return json.RootElement.Clone();
    }

    public bool IsSigned(string header, byte[] body)
    {
        var secret = SigningSecret;
        var parts = header.Split(',', StringSplitOptions.TrimEntries);
        var timestamp = parts.FirstOrDefault(part => part.StartsWith("t=", StringComparison.Ordinal))?[2..];
        if (string.IsNullOrWhiteSpace(secret) || !long.TryParse(timestamp, out var seconds))
            return false;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (seconds < now - 300 || seconds > now + 300) return false;

        var signed = Encoding.ASCII.GetBytes(timestamp + ".").Concat(body).ToArray();
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed);
        foreach (var part in parts.Where(value => value.StartsWith("v1=", StringComparison.Ordinal) && value.Length == 67))
        {
            var supplied = new byte[32];
            if (Convert.FromHexString(part.AsSpan(3), supplied, out _, out _) == System.Buffers.OperationStatus.Done &&
                CryptographicOperations.FixedTimeEquals(expected, supplied))
                return true;
        }
        return false;
    }
}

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

public class CheckoutExpiry(IServiceScopeFactory scopes, ILogger<CheckoutExpiry> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DB>();
                var stripe = scope.ServiceProvider.GetRequiredService<BookingPayments>();
                var confirmation = scope.ServiceProvider.GetRequiredService<PaymentConfirmation>();
                var now = DateTime.Now;
                var sessions = await db.Payments.Where(p => p.Status == BookingStatus.Pending &&
                    p.ExpiresAt <= now && p.SessionId != null)
                    .OrderBy(p => p.ExpiresAt).Select(p => p.SessionId!).ToListAsync(stoppingToken);
                foreach (var id in sessions)
                {
                    if (stoppingToken.IsCancellationRequested) break;
                    try
                    {
                        await confirmation.Update(await stripe.Close(id));
                    }
                    catch (Exception ex)
                    {
                        db.ChangeTracker.Clear();
                        logger.LogWarning(ex, "Could not reconcile expired checkout {SessionId}", id);
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not check expired cinema checkouts");
            }
        }
    }
}
