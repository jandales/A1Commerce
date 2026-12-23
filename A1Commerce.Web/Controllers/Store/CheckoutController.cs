using A1Commerce.Core.DTO;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Web.Customers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace A1Commerce.Web.Controllers.Store
{
    [ApiController]
    [Route("api/store/checkout")]
    [Route("api/v{version:apiVersion}/store/checkout")]
    [AllowAnonymous]
    public class CheckoutController : ControllerBase
    {
        private readonly CheckOutBusinessLayer _checkout;
        private readonly CurrentCustomer _customer;

        public CheckoutController(CheckOutBusinessLayer checkout, CurrentCustomer customer)
        {
            _checkout = checkout;
            _customer = customer;
        }

        [EnableRateLimiting("auth")]
        [HttpPost]
        public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
        {
            request.CustomerId = await _customer.RequireIdAsync();

            var result = await _checkout.CheckoutAsync(request, cancellationToken);
            return Ok(ApiResponse<object>.SuccessResult(result));
        }
    }
}
