using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using Microsoft.AspNetCore.Authorization;

namespace A1Commerce.Web.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    public class CourierController : BaseController<Courier>
    {
        public CourierController(ICourierBusinessLayer service) : base(service)
        {
        }
    }
}
