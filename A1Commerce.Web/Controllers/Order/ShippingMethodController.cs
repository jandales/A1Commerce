using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using Microsoft.AspNetCore.Authorization;

namespace A1Commerce.Web.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class ShippingMethodController : BaseController<ShippingMethod>
    {
        public ShippingMethodController(IShippingMethodBusinessLayer service) : base(service)
        {
        }
    }
}
