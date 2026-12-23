using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    /// <summary>
    /// Vendors: plain CRUD. A duplicate name is rejected by the unique index and deleting a vendor that
    /// receipts use by the FK (both 409 through GlobalExceptionHandler).
    /// </summary>
    public class VendorBusinessLayer : BaseBusinessLayer<Vendor>, IVendorBusinessLayer
    {
        public VendorBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }
    }
}
