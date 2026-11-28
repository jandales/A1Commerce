using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using Microsoft.AspNetCore.Authorization;

namespace A1Commerce.Web.Controllers
{
    /// <summary>
    /// Vendors that deliver stock. Administrators only. A vendor with receipts cannot be deleted (409): set IsActive to false.
    /// </summary>
    [Authorize(Roles = Roles.Admin)]
    public class VendorController : BaseController<Vendor>
    {
        public VendorController(IVendorBusinessLayer service) : base(service)
        {
        }
    }
}
