using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IStockReceiptBusinessLayer : IBusinessLayer<StockReceipt>
    {
        /// <summary>
        /// Posts a draft: adds every line to stock and writes one movement per line, all in one transaction.
        /// 404 unknown receipt, 409 already posted, 422 no lines. Returns the posted receipt.
        /// </summary>
        Task<StockReceipt> PostAsync(int id);
    }
}
