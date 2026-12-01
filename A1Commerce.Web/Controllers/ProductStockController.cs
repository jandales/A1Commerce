using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    /// <summary>
    /// Read-only stock balance of a product. Administrators only. Not a BaseController: balances change only through
    /// stock operations (posting a receipt), never by a direct write.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    [Authorize(Roles = Roles.Admin)]
    public class ProductStockController : ControllerBase
    {
        private readonly IProductStockBusinessLayer _stocks;
        private readonly ITranslator _translator;

        public ProductStockController(IProductStockBusinessLayer stocks, ITranslator translator)
        {
            _stocks = stocks;
            _translator = translator;
        }

        /// <summary>One balance per received variant ("Color: Black / Size: M"); a product without options has a single row with no variant.</summary>
        [HttpGet("{productId}/variants")]
        public async Task<IActionResult> GetVariants(int productId)
        {
            var rows = await _stocks.GetVariantsAsync(productId);

            return Ok(ApiResponse<object>.SuccessResult(rows, _translator.Get("messages.retrieved_many")));
        }

        /// <summary>Available units, damaged units and weighted-average cost. Zeros for a product never received.</summary>
        [HttpGet("{productId}")]
        public async Task<IActionResult> GetByProduct(int productId)
        {
            var stock = await _stocks.GetByProductIdAsync(productId);

            return Ok(ApiResponse<object>.SuccessResult(stock, _translator.Get("messages.retrieved")));
        }
    }
}
