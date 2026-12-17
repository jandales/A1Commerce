using A1Commerce.BusinessLayer;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using A1Commerce.Web.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreCategoryBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.CategoryBusinessLayer;

namespace A1Commerce.Web.Controllers.Store
{
    [ApiController]
    [Route("api/store/categories")]
    [Route("api/v{version:apiVersion}/store/categories")]
    [AllowAnonymous]
    public class StoreCategoryController : ControllerBase
    {
        private readonly StoreCategoryBusinessLayer _categories;
        private readonly ITranslator _translator;

        public StoreCategoryController(StoreCategoryBusinessLayer categories, ITranslator translator)
        {
            _categories = categories;
            _translator = translator;
        }

        [HttpGet]
        public async Task<IActionResult> Get(
            [ModelBinder(BinderType = typeof(GetRequestModelBinder))]
            GetRequest request)
        {
            var response = await _categories.GetAsync(request);

            var message = response.MessageKey != null ? _translator.Get(response.MessageKey) : response.Message;

            if (!response.Success)
                return BadRequest(ApiResponse<object?>.Failure(message ?? _translator.Get("errors.request_failed")));

            return Ok(ApiResponse<object?>.SuccessResult(response.Data, message, response.Pagination));
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var category = await _categories.GetByIdAsync(id);

            if (category == null)
                return NotFound(ApiResponse<object?>.Failure(_translator.Get("messages.not_found")));

            return Ok(ApiResponse<object>.SuccessResult(category, _translator.Get("messages.retrieved")));
        }
    }
}
