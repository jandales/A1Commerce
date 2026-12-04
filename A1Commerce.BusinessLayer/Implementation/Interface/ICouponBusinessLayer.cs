using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface ICouponBusinessLayer : IBusinessLayer<Coupon>
    {
        Task<CouponCheckResult> CheckAsync(CouponCheckRequest request);
    }
}
