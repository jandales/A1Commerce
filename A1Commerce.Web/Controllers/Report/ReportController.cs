using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    [Authorize(Roles = Roles.Admin)]
    public class ReportController : ControllerBase
    {
        private readonly IReportService _reports;
        private readonly ITranslator _translator;

        public ReportController(IReportService reports, ITranslator translator)
        {
            _reports = reports;
            _translator = translator;
        }

        private IActionResult Ok<T>(T data) => base.Ok(ApiResponse<T>.SuccessResult(data, _translator.Get("messages.retrieved")));

        [HttpGet("overview")]
        public async Task<IActionResult> Overview([FromQuery] ReportQuery query) => Ok(await _reports.OverviewAsync(query));

        [HttpGet("products")]
        public async Task<IActionResult> Products([FromQuery] ReportQuery query) => Ok(await _reports.ProductsAsync(query));

        [HttpGet("products/{id}/variants")]
        public async Task<IActionResult> Variants(int id, [FromQuery] ReportQuery query) => Ok(await _reports.VariantsAsync(query, id));

        [HttpGet("categories")]
        public async Task<IActionResult> Categories([FromQuery] ReportQuery query) => Ok(await _reports.CategoriesAsync(query));

        [HttpGet("payments")]
        public async Task<IActionResult> Payments([FromQuery] ReportQuery query) => Ok(await _reports.PaymentsAsync(query));

        [HttpGet("channels")]
        public async Task<IActionResult> Channels([FromQuery] ReportQuery query) => Ok(await _reports.ChannelsAsync(query));

        [HttpGet("customers")]
        public async Task<IActionResult> Customers([FromQuery] ReportQuery query) => Ok(await _reports.CustomersAsync(query));

        [HttpGet("discounts")]
        public async Task<IActionResult> Discounts([FromQuery] ReportQuery query) => Ok(await _reports.DiscountsAsync(query));

        [HttpGet("inventory")]
        public async Task<IActionResult> Inventory([FromQuery] ReportQuery query) => Ok(await _reports.InventoryAsync(query));

        [HttpGet("{tab}/export")]
        public async Task<IActionResult> Export(string tab, [FromQuery] ReportQuery query, [FromQuery] int? productId)
        {
            var file = await _reports.ExportAsync(tab, query, productId);

            return File(file.Content, "text/csv; charset=utf-8", file.FileName);
        }
    }
}
