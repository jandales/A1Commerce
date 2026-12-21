using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Exceptions;
using A1Commerce.Core.Localization;
using A1Commerce.Infrastructure;
using A1Commerce.BusinessLayer.Implementation.Checkout;
using A1Commerce.Web.Customers;
using A1Commerce.BusinessLayer.Implementation.Payments;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace A1Commerce.Web.Controllers.Store
{
    [ApiController]
    [Route("api/store/checkout")]
    [Route("api/v{version:apiVersion}/store/checkout")]
    [AllowAnonymous]
    public class StoreCheckoutController : ControllerBase
    {
        private readonly StoreCheckoutService _checkout;
        private readonly ICustomerBusinessLayer _customers;
        private readonly IPayPalClient _payPal;
        private readonly IStoreSettings _settings;
        private readonly I25DbContext _db;
        private readonly CustomerOptions _customerOptions;
        private readonly ITranslator _translator;

        public StoreCheckoutController(
            StoreCheckoutService checkout,
            ICustomerBusinessLayer customers,
            IPayPalClient payPal,
            IStoreSettings settings,
            I25DbContext db,
            IOptions<CustomerOptions> customerOptions,
            ITranslator translator)
        {
            _checkout = checkout;
            _customers = customers;
            _payPal = payPal;
            _settings = settings;
            _db = db;
            _customerOptions = customerOptions.Value;
            _translator = translator;
        }

        [HttpGet("options")]
        public async Task<IActionResult> Options()
        {
            var settings = await _settings.GetAsync();
            var shippingMethods = await _db.ShippingMethods
                .AsNoTracking()
                .Where(m => m.IsActive)
                .OrderBy(m => m.Fee).ThenBy(m => m.Name)
                .Select(m => new { m.id, m.Name, m.Fee })
                .ToListAsync();

            var options = new
            {
                PayPalClientId = _payPal.IsConfigured ? _payPal.ClientId : null,
                CashOnDeliveryEnabled = settings.CashOnDeliveryEnabled,
                Currency = settings.CurrencyCode,
                ShippingMethods = shippingMethods
            };

            return Ok(ApiResponse<object>.SuccessResult(options, _translator.Get("messages.retrieved")));
        }

        [EnableRateLimiting("auth")]
        [HttpPost("paypal")]
        public async Task<IActionResult> StartPayPal([FromBody] StoreCheckoutRequest request, CancellationToken cancellationToken)
        {
            var customer = await CurrentCustomerAsync();
            await Validate(request);

            var started = await _checkout.StartAsync(customer, request, cancellationToken);
            return Ok(ApiResponse<object>.SuccessResult(started, _translator.Get("checkout.started")));
        }

        [EnableRateLimiting("auth")]
        [HttpPost("cod")]
        public async Task<IActionResult> PlaceCashOnDelivery([FromBody] StoreCheckoutRequest request)
        {
            var customer = await CurrentCustomerAsync();
            await Validate(request);

            var result = await _checkout.PlaceCashOnDeliveryAsync(customer, request);
            return Ok(ApiResponse<object>.SuccessResult(result, _translator.Get("checkout.cod_placed")));
        }

        [EnableRateLimiting("auth")]
        [HttpPost("coupon")]
        public async Task<IActionResult> CheckCoupon([FromBody] StoreCouponRequest request)
        {
            var customer = await CurrentCustomerAsync();
            await Validate(request);

            var result = await _checkout.CheckCouponAsync(customer, request);
            return Ok(ApiResponse<object>.SuccessResult(result, _translator.Get("messages.retrieved")));
        }

        [HttpPost("paypal/{orderId:int}/capture")]
        public async Task<IActionResult> CapturePayPal(int orderId, CancellationToken cancellationToken)
        {
            var customer = await CurrentCustomerAsync();
            var result = await _checkout.CaptureAsync(customer.Id, orderId, cancellationToken);
            return Ok(ApiResponse<object>.SuccessResult(result, _translator.Get(result.Status == "paid" ? "checkout.paid" : "checkout.processing")));
        }

        [HttpPost("paypal/{orderId:int}/cancel")]
        public async Task<IActionResult> CancelPayPal(int orderId)
        {
            var customer = await CurrentCustomerAsync();
            await _checkout.CancelAsync(customer.Id, orderId);
            return Ok(ApiResponse<object?>.SuccessResult(null, _translator.Get("checkout.cancelled")));
        }

        private async Task<CustomerProfile> CurrentCustomerAsync()
        {
            var result = await HttpContext.AuthenticateAsync(CustomerAuth.Scheme);

            if (!int.TryParse(result.Principal?.FindFirst("sub")?.Value, out var id))
                throw new UnauthorizedException();

            var profile = await _customers.GetMeAsync(id);

            if (_customerOptions.RequireEmailVerification && !profile.EmailVerified)
                throw new ForbiddenException("Verify your email address first. Check your inbox for the link.").WithKey("customers.email_not_verified");

            return profile;
        }

        private async Task Validate<T>(T model)
        {
            var validator = HttpContext.RequestServices.GetService<IValidator<T>>();

            if (validator != null)
                await validator.ValidateAndThrowAsync(model);
        }
    }
}
