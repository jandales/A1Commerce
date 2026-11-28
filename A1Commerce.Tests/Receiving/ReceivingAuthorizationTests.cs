using System.Reflection;
using A1Commerce.Core.Auth;
using A1Commerce.Web.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace A1Commerce.Tests.Receiving
{
    /// <summary>Non-admin users get 403: every receiving controller is restricted to the Admin role.</summary>
    public class ReceivingAuthorizationTests
    {
        [Theory]
        [InlineData(typeof(VendorController))]
        [InlineData(typeof(StockReceiptController))]
        [InlineData(typeof(ProductStockController))]
        [InlineData(typeof(StockMovementController))]
        public void Controller_is_admin_only(Type controller)
        {
            var authorize = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true);

            Assert.Contains(authorize, a => a.Roles == Roles.Admin);
            Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
            Assert.DoesNotContain(
                controller.GetMethods(BindingFlags.Public | BindingFlags.Instance),
                m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null);
        }
    }
}
