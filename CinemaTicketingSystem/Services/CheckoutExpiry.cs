using Microsoft.EntityFrameworkCore;

namespace CinemaTicketingSystem.Services;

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
