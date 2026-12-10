using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CinemaTicketingSystem.Controllers;

public class PaymentController(BookingPayments stripe, PaymentConfirmation confirmation) : Controller
{
    [AllowAnonymous]
    [HttpPost]
    [IgnoreAntiforgeryToken]
    [RequestSizeLimit(256 * 1024)]
    public async Task<IActionResult> Webhook()
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body);
        var bytes = body.ToArray();
        if (!stripe.IsSigned(Request.Headers["Stripe-Signature"].ToString(), bytes)) return BadRequest();

        using var json = JsonDocument.Parse(bytes);
        var type = json.RootElement.GetProperty("type").GetString();
        if (type is "checkout.session.completed" or "checkout.session.expired")
            await confirmation.Update(json.RootElement.GetProperty("data").GetProperty("object"));

        return Ok();
    }
}
