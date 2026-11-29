using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    /// <summary>
    /// Stock receipts (docs/receiving-implementation.md). Administrators only.
    /// From BaseController: POST creates a Draft with nested lines, PUT replaces a Draft's header and lines, DELETE deletes
    /// a Draft (409 once posted), GET /{id} returns the receipt with vendor and lines, GET /get filters, sorts and pages.
    /// Number, Status, CreatedByUserId and the Posted* fields are set by the server (StockReceiptBusinessLayer);
    /// values sent for them are ignored.
    /// </summary>
    [Authorize(Roles = Roles.Admin)]
    public class StockReceiptController : BaseController<StockReceipt>
    {
        private readonly IStockReceiptBusinessLayer _receipts;

        public StockReceiptController(IStockReceiptBusinessLayer receipts) : base(receipts)
        {
            _receipts = receipts;
        }

        /// <summary>Takes a posted receipt's units back out of stock and makes it a draft again. 409 if it is not posted or the units are gone.</summary>
        [HttpPost("{id}/unpost")]
        public async Task<IActionResult> Unpost(int id)
        {
            var receipt = await _receipts.UnpostAsync(id);
            await EvictResponseCacheAsync();

            return OkResponse(receipt, Translate("receipts.unposted"));
        }

        /// <summary>Adds the receipt's lines to stock and locks it. 409 if already posted, 422 if it has no lines.</summary>
        [HttpPost("{id}/post")]
        public async Task<IActionResult> Post(int id)
        {
            var receipt = await _receipts.PostAsync(id);
            await EvictResponseCacheAsync();

            return OkResponse(receipt, Translate("receipts.posted"));
        }
    }
}
