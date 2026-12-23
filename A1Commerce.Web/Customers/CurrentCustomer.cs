using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Exceptions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace A1Commerce.Web.Customers
{
    public sealed class CurrentCustomer
    {
        private readonly IHttpContextAccessor _accessor;
        private readonly ICustomerBusinessLayer _customers;
        private readonly CustomerOptions _options;

        public CurrentCustomer(IHttpContextAccessor accessor, ICustomerBusinessLayer customers, IOptions<CustomerOptions> options)
        {
            _accessor = accessor;
            _customers = customers;
            _options = options.Value;
        }

        public async Task<int> RequireIdAsync()
        {
            var result = await _accessor.HttpContext!.AuthenticateAsync(CustomerAuth.Scheme);

            if (!int.TryParse(result.Principal?.FindFirst("sub")?.Value, out var id))
                throw new UnauthorizedException();

            var profile = await _customers.GetMeAsync(id);

            if (_options.RequireEmailVerification && !profile.EmailVerified)
                throw new ForbiddenException("Verify your email address first. Check your inbox for the link.").WithKey("customers.email_not_verified");

            return id;
        }
    }
}
