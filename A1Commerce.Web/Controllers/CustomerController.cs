using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Web.Customers;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace A1Commerce.Web.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class CustomerController : BaseController<Customer>
    {
        private readonly ICustomerBusinessLayer _customers;
        private readonly ICustomerAccountService _accounts;
        private readonly CustomerOptions _options;

        public CustomerController(ICustomerBusinessLayer customers, ICustomerAccountService accounts, IOptions<CustomerOptions> options) : base(customers)
        {
            _customers = customers;
            _accounts = accounts;
            _options = options.Value;
        }

        private async Task Validate<T>(T model)
        {
            var validator = HttpContext.RequestServices.GetService<IValidator<T>>();

            if (validator != null)
                await validator.ValidateAndThrowAsync(model);
        }

        private async Task<int> CurrentCustomerIdAsync()
        {
            var result = await HttpContext.AuthenticateAsync(CustomerAuth.Scheme);

            return int.TryParse(result.Principal?.FindFirst("sub")?.Value, out var id) ? id : throw new UnauthorizedException();
        }

        [HttpPost("create")]
        public async Task<IActionResult> CreateCustomer([FromBody] CreateCustomerRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            return OkResponse(await _accounts.CreateAsync(request, cancellationToken), Translate("messages.created"));
        }

        [HttpGet("{id}/addresses")]
        public async Task<IActionResult> GetAddresses(int id) =>
            OkResponse(await _customers.GetAddressesAsync(id), Translate("messages.retrieved_many"));

        [HttpPut("{id}/addresses")]
        public async Task<IActionResult> SaveAddresses(int id, [FromBody] List<CustomerAddressDto> addresses)
        {
            await Validate(new UpdateCustomerAddressesRequest { Addresses = addresses });
            return OkResponse(await _customers.SaveAddressesAsync(id, addresses), Translate("messages.updated"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterCustomerRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            var result = await _accounts.RegisterAsync(request, cancellationToken);
            return OkResponse(result, Translate(result.EmailVerificationRequired ? "customers.registered_verify" : "auth.registered"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginCustomerRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            return OkResponse(await _accounts.LoginAsync(request, cancellationToken), Translate("auth.logged_in"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] RefreshCustomerRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            return OkResponse(await _accounts.RefreshAsync(request.RefreshToken, cancellationToken));
        }

        [AllowAnonymous]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] RefreshCustomerRequest request, CancellationToken cancellationToken)
        {
            await _accounts.LogoutAsync(request.RefreshToken, cancellationToken);
            return OkResponse<object?>(null, Translate("auth.logged_out"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] CustomerEmailRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            await _accounts.ForgotPasswordAsync(request.Email, cancellationToken);
            return OkResponse<object?>(null, Translate("customers.reset_sent"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetCustomerPasswordRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            await _accounts.ResetPasswordAsync(request, cancellationToken);
            return OkResponse<object?>(null, Translate("customers.password_reset"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("verify-email")]
        public async Task<IActionResult> VerifyEmail([FromBody] VerifyCustomerEmailRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            await _accounts.VerifyEmailAsync(request, cancellationToken);
            return OkResponse<object?>(null, Translate("customers.email_verified"));
        }

        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("resend-verification")]
        public async Task<IActionResult> ResendVerification([FromBody] CustomerEmailRequest request, CancellationToken cancellationToken)
        {
            await Validate(request);
            await _accounts.ResendVerificationAsync(request.Email, cancellationToken);
            return OkResponse<object?>(null, Translate("customers.verification_sent"));
        }

        [AllowAnonymous]
        [HttpGet("me")]
        public async Task<IActionResult> GetMe()
        {
            var profile = await _customers.GetMeAsync(await CurrentCustomerIdAsync());
            EnsureVerified(profile);
            return OkResponse(profile, Translate("messages.retrieved"));
        }

        [AllowAnonymous]
        [HttpPut("me")]
        public async Task<IActionResult> UpdateMe([FromBody] UpdateCustomerRequest request)
        {
            var id = await CurrentCustomerIdAsync();
            await Validate(request);
            EnsureVerified(await _customers.GetMeAsync(id));
            return OkResponse(await _customers.UpdateMeAsync(id, request), Translate("messages.updated"));
        }

        private void EnsureVerified(CustomerProfile profile)
        {
            if (_options.RequireEmailVerification && !profile.EmailVerified)
                throw new ForbiddenException("Verify your email address first. Check your inbox for the link.").WithKey("customers.email_not_verified");
        }
    }
}
