using A1Commerce.BusinessLayer;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.BusinessLayer.Parameters;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Localization;
using A1Commerce.Web.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    /// <summary>
    /// The stock ledger, read-only. Administrators only. Not a BaseController: movements are append-only and are
    /// written only by stock operations, so there is no POST / PUT / DELETE.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    [Authorize(Roles = Roles.Admin)]
    public class StockMovementController : ControllerBase
    {
        private readonly IBusinessLayer<StockMovement> _movements;
        private readonly ITranslator _translator;

        public StockMovementController(IBusinessLayer<StockMovement> movements, ITranslator translator)
        {
            _movements = movements;
            _translator = translator;
        }

        /// <summary>
        /// Movements with the usual Filters / Sorts / Page / PageSize. <c>?productId=5</c> is a shortcut for a
        /// ProductId filter (combined with AND). Newest first unless Sorts are given.
        /// </summary>
        [HttpGet("get")]
        public async Task<IActionResult> Get(
            [ModelBinder(BinderType = typeof(GetRequestModelBinder))] GetRequest request,
            [FromQuery] int? productId)
        {
            if (productId.HasValue)
            {
                request.Filters.Add(new GetFilter
                {
                    column = nameof(StockMovement.ProductId),
                    value = productId.Value.ToString(),
                    condition = "="
                });
            }

            if (request.Sorts.Count == 0)
                request.Sorts.Add(new GetSort { Column = nameof(BaseEntity.id), Direction = "desc" });

            var response = await _movements.GetAsync(request);
            var message = response.MessageKey != null ? _translator.Get(response.MessageKey) : response.Message;

            if (!response.Success)
                return BadRequest(ApiResponse<object?>.Failure(message ?? _translator.Get("errors.request_failed")));

            return Ok(ApiResponse<object?>.SuccessResult(response.Data, message, response.Pagination));
        }
    }
}
