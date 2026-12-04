using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IOrderBusinessLayer : IBusinessLayer<Order>
    {
        Task<Order> CreateManualAsync(ManualOrderRequest request);

        Task<Order> MarkPaidAsync(int id, MarkOrderPaidRequest request);

        Task<Order> ShipAsync(int id, int? courierId = null, string? trackingNumber = null);

        Task<Order> DeliverAsync(int id);

        Task<Order> CancelAsync(int id, CancelOrderRequest request);
    }
}
