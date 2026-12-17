using A1Commerce.BusinessLayer;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using A1Commerce.Web.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreProductBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.ProductBusinessLayer;

namespace A1Commerce.Web.Controllers.Store
{
    [ApiController]
    [Route("api/store/products")]
    [Route("api/v{version:apiVersion}/store/products")]
    [AllowAnonymous]
    public class StoreProductController : ControllerBase
    {
        private readonly StoreProductBusinessLayer _products;
        private readonly ITranslator _translator;

        public StoreProductController(StoreProductBusinessLayer products, ITranslator translator)
        {
            _products = products;
            _translator = translator;
        }

        [HttpGet]
        public async Task<IActionResult> Get(
            [ModelBinder(BinderType = typeof(GetRequestModelBinder))]
            GetRequest request)
        {
            var response = await _products.GetAsync(request);

            var message = response.MessageKey != null ? _translator.Get(response.MessageKey) : response.Message;

            if (!response.Success)
                return BadRequest(ApiResponse<object?>.Failure(message ?? _translator.Get("errors.request_failed")));

            return Ok(ApiResponse<object?>.SuccessResult(response.Data, message, response.Pagination));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var product = await _products.GetByIdAsync(id);

            if (product == null)
                return NotFound(ApiResponse<object?>.Failure(_translator.Get("messages.not_found")));

            return Ok(ApiResponse<object>.SuccessResult(product, _translator.Get("messages.retrieved")));
        }
    }
}
