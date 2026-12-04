using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class OrderController : BaseController<Order>
    {
        private readonly IOrderBusinessLayer _orders;

        public OrderController(IOrderBusinessLayer orders) : base(orders)
        {
            _orders = orders;
        }

        private async Task Validate<T>(T model)
        {
            var validator = HttpContext.RequestServices.GetService<IValidator<T>>();

            if (validator != null)
                await validator.ValidateAndThrowAsync(model);
        }

        [HttpPost("manual")]
        public async Task<IActionResult> CreateManual([FromBody] ManualOrderRequest request)
        {
            await Validate(request);
            var order = await _orders.CreateManualAsync(request);
            await EvictResponseCacheAsync();

            return OkResponse(order, Translate("orders.created"));
        }

        [HttpPost("{id}/mark-paid")]
        public async Task<IActionResult> MarkPaid(int id, [FromBody] MarkOrderPaidRequest request)
        {
            await Validate(request);
            var order = await _orders.MarkPaidAsync(id, request);
            await EvictResponseCacheAsync();

            return OkResponse(order, Translate("orders.paid"));
        }

        [HttpPost("{id}/ship")]
        public async Task<IActionResult> Ship(int id, [FromBody] ShipOrderRequest? request = null)
        {
            var order = await _orders.ShipAsync(id, request?.CourierId, request?.TrackingNumber);
            await EvictResponseCacheAsync();

            return OkResponse(order, Translate("orders.shipped"));
        }

        [HttpPost("{id}/deliver")]
        public async Task<IActionResult> Deliver(int id)
        {
            var order = await _orders.DeliverAsync(id);
            await EvictResponseCacheAsync();

            return OkResponse(order, Translate("orders.delivered"));
        }

        [HttpPost("{id}/cancel")]
        public async Task<IActionResult> Cancel(int id, [FromBody] CancelOrderRequest request)
        {
            await Validate(request);
            var order = await _orders.CancelAsync(id, request);
            await EvictResponseCacheAsync();

            return OkResponse(order, Translate("orders.cancelled"));
        }
    }
}
