using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class CouponController : BaseController<Coupon>
    {
        private readonly ICouponBusinessLayer _coupons;

        public CouponController(ICouponBusinessLayer service) : base(service)
        {
            _coupons = service;
        }

        [HttpPost("check")]
        public async Task<IActionResult> Check([FromBody] CouponCheckRequest request)
        {
            return OkResponse(await _coupons.CheckAsync(request));
        }
    }
}
