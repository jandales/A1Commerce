using System.Text;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.BusinessLayer.Implementation.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [ApiController]
    [Route("api/webhooks/paypal")]
    [Route("api/v{version:apiVersion}/webhooks/paypal")]
    [AllowAnonymous]
    public class PayPalWebhookController : ControllerBase
    {
        private readonly IPayPalWebhookService _webhooks;

        public PayPalWebhookController(IPayPalWebhookService webhooks)
        {
            _webhooks = webhooks;
        }

        [RequestSizeLimit(1_000_000)]
        [HttpPost]
        public async Task<IActionResult> Receive(CancellationToken cancellationToken)
        {
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            var body = await reader.ReadToEndAsync(cancellationToken);

            var headers = new PayPalWebhookHeaders(
                Request.Headers["PAYPAL-TRANSMISSION-ID"],
                Request.Headers["PAYPAL-TRANSMISSION-TIME"],
                Request.Headers["PAYPAL-TRANSMISSION-SIG"],
                Request.Headers["PAYPAL-CERT-URL"],
                Request.Headers["PAYPAL-AUTH-ALGO"]);

            await _webhooks.ProcessAsync(headers, body, cancellationToken);
            return Ok();
        }
    }
}
