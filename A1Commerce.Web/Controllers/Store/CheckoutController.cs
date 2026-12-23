using A1Commerce.Core.DTO;
using A1Commerce.BusinessLayer.Implementation;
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

        public CheckoutController(CheckOutBusinessLayer checkout)
        {
            _checkout = checkout;
        }

        [EnableRateLimiting("auth")]
        [HttpPost]
        public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
        {
            var result = await _checkout.CheckoutAsync(request, cancellationToken);
            return Ok(ApiResponse<object>.SuccessResult(result));
        }
    }
}
