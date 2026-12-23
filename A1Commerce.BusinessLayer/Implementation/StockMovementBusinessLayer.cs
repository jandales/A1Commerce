using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.BusinessLayer.Parameters;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    /// <summary>The stock ledger, read-only. Adds the variant name to each movement it lists.</summary>
    public class StockMovementBusinessLayer : BaseBusinessLayer<StockMovement>
    {
        public StockMovementBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        public override async Task<GetResponse> GetAsync(GetRequest request)
        {
            var response = await base.GetAsync(request);

            if (response.Data is IEnumerable<StockMovement> movements)
            {
                var list = movements.ToList();
                var names = await VariantNames.LoadAsync(_context, list.Select(m => (m.ProductAttributeId, m.ProductAttributeValueId)));

                foreach (var movement in list)
                    movement.VariantName = names.GetValueOrDefault((movement.ProductAttributeId, movement.ProductAttributeValueId));
            }

            return response;
        }
    }
}
