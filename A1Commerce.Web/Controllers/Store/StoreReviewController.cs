using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Exceptions;
using A1Commerce.Core.Localization;
using A1Commerce.Web.Customers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace A1Commerce.Web.Controllers.Store
{
    [ApiController]
    [Route("api/store/products/{productId:int}/reviews")]
    [Route("api/v{version:apiVersion}/store/products/{productId:int}/reviews")]
    [AllowAnonymous]
    public class StoreReviewController : ControllerBase
    {
        private readonly IReviewBusinessLayer _reviews;
        private readonly ICustomerBusinessLayer _customers;
        private readonly CustomerOptions _customerOptions;
        private readonly ITranslator _translator;

        public StoreReviewController(
            IReviewBusinessLayer reviews,
            ICustomerBusinessLayer customers,
            IOptions<CustomerOptions> customerOptions,
            ITranslator translator)
        {
            _reviews = reviews;
            _customers = customers;
            _customerOptions = customerOptions.Value;
            _translator = translator;
        }

        [HttpGet]
        public async Task<IActionResult> List(int productId)
        {
            var customerId = await SignedInCustomerIdAsync();
            var reviews = await _reviews.StoreListAsync(productId, customerId);
            return Ok(ApiResponse<StoreProductReviews>.SuccessResult(reviews, _translator.Get("messages.retrieved_many")));
        }

        [HttpPost]
        public async Task<IActionResult> Submit(int productId, [FromBody] SubmitReviewRequest request)
        {
            var customerId = await CurrentCustomerIdAsync();
            var isEdit = (await _reviews.StoreListAsync(productId, customerId)).Mine != null;

            await _reviews.SubmitAsync(customerId, productId, request.Rating, request.Comment);

            var reviews = await _reviews.StoreListAsync(productId, customerId);
            return Ok(ApiResponse<StoreProductReviews>.SuccessResult(reviews, _translator.Get(isEdit ? "reviews.updated" : "reviews.posted")));
        }

        [HttpDelete("mine")]
        public async Task<IActionResult> DeleteMine(int productId)
        {
            var customerId = await CurrentCustomerIdAsync();
            await _reviews.DeleteOwnAsync(customerId, productId);

            var reviews = await _reviews.StoreListAsync(productId, customerId);
            return Ok(ApiResponse<StoreProductReviews>.SuccessResult(reviews, _translator.Get("reviews.deleted")));
        }

        private async Task<int?> SignedInCustomerIdAsync()
        {
            var result = await HttpContext.AuthenticateAsync(CustomerAuth.Scheme);
            return int.TryParse(result.Principal?.FindFirst("sub")?.Value, out var id) ? id : null;
        }

        private async Task<int> CurrentCustomerIdAsync()
        {
            var id = await SignedInCustomerIdAsync() ?? throw new UnauthorizedException();

            var profile = await _customers.GetMeAsync(id);

            if (_customerOptions.RequireEmailVerification && !profile.EmailVerified)
                throw new ForbiddenException("Verify your email address first. Check your inbox for the link.").WithKey("customers.email_not_verified");

            return id;
        }
    }

    public class SubmitReviewRequest
    {
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;
    }
}
