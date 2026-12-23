using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CourierBusinessLayer : BaseBusinessLayer<Courier>, ICourierBusinessLayer
    {
        public CourierBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        /// <summary>A courier that delivered orders stays, so the orders keep it; turn it off instead.</summary>
        public override async Task DeleteAsync(Courier entity)
        {
            if (await _context.Orders.AnyAsync(o => o.CourierId == entity.id))
            {
                throw new ConflictException("This courier is on one or more orders and cannot be deleted. Turn it off instead.")
                    .WithKey("orders.courier_in_use");
            }

            await base.DeleteAsync(entity);
        }
    }
}
