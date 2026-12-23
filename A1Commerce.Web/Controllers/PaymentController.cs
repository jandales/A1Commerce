using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using A1Commerce.Web.Customers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace A1Commerce.Web.Controllers
{
    [ApiController]
    [Route("api/payments")]
    [Route("api/v{version:apiVersion}/payments")]
    public class PaymentController : ControllerBase
    {
        private readonly IPaymentService _payments;
        private readonly CurrentCustomer _customer;
        private readonly ITranslator _translator;

        public PaymentController(IPaymentService payments, CurrentCustomer customer, ITranslator translator)
        {
            _payments = payments;
            _customer = customer;
            _translator = translator;
        }

        [AllowAnonymous]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
        {
            var payment = await _payments.GetAsync(id, await OwnerAsync(), cancellationToken);
            return Ok(ApiResponse<PaymentDetailsDto>.SuccessResult(payment, _translator.Get("messages.retrieved")));
        }

        [AllowAnonymous]
        [HttpGet("order/{orderId:int}")]
        public async Task<IActionResult> GetByOrder(int orderId, CancellationToken cancellationToken)
        {
            var payments = await _payments.GetByOrderAsync(orderId, await OwnerAsync(), cancellationToken);
            return Ok(ApiResponse<List<PaymentDetailsDto>>.SuccessResult(payments, _translator.Get("messages.retrieved_many")));
        }

        [AllowAnonymous]
        [HttpPost("{id:int}/capture")]
        public async Task<IActionResult> Capture(int id, CancellationToken cancellationToken)
        {
            var result = await _payments.CaptureAsync(id, await _customer.RequireIdAsync(), cancellationToken);
            return Ok(ApiResponse<PaymentResult>.SuccessResult(result, result.Message));
        }

        [AllowAnonymous]
        [HttpPost("{id:int}/cancel")]
        public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
        {
            var result = await _payments.CancelAsync(id, await _customer.RequireIdAsync(), cancellationToken);
            return Ok(ApiResponse<PaymentResult>.SuccessResult(result, result.Message));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("{id:int}/retry")]
        public async Task<IActionResult> Retry(int id, CancellationToken cancellationToken)
        {
            var result = await _payments.RetryAsync(id, await _customer.RequireIdAsync(), cancellationToken);
            return Ok(ApiResponse<PaymentResult>.SuccessResult(result, result.Message));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost("{id:int}/refund")]
        public async Task<IActionResult> Refund(int id, [FromBody] RefundPaymentRequest request, CancellationToken cancellationToken)
        {
            var payment = await _payments.RefundAsync(id, request, cancellationToken);
            return Ok(ApiResponse<PaymentDetailsDto>.SuccessResult(payment, _translator.Get("payments.refunded")));
        }

        private async Task<int?> OwnerAsync()
        {
            if (User.IsInRole(Roles.Admin))
                return null;

            return await _customer.RequireIdAsync();
        }
    }
}
