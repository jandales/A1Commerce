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

        /// <summary>
        /// Takes a posted receipt back to Draft: removes its units from stock and writes a reversing movement per line.
        /// 404 unknown receipt, 409 not posted or the units are no longer on hand. Returns the draft.
        /// </summary>
        Task<StockReceipt> UnpostAsync(int id);
    }
}
