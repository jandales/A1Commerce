using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CourierBusinessLayer : BaseBusinessLayer<Courier>, ICourierBusinessLayer
    {
        public CourierBusinessLayer(IRepository db) : base(db)
        {
        }
    }
}
