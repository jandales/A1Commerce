using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IReportService
    {
        Task<ReportOverviewDto> OverviewAsync(ReportQuery query);

        Task<ReportResult<List<ReportProductRowDto>>> ProductsAsync(ReportQuery query);

        Task<ReportResult<List<ReportVariantRowDto>>> VariantsAsync(ReportQuery query, int productId);

        Task<ReportResult<List<ReportCategoryRowDto>>> CategoriesAsync(ReportQuery query);

        Task<ReportResult<ReportPaymentsDto>> PaymentsAsync(ReportQuery query);

        Task<ReportResult<List<ReportGroupRowDto>>> ChannelsAsync(ReportQuery query);

        Task<ReportResult<ReportCustomersDto>> CustomersAsync(ReportQuery query);

        Task<ReportResult<List<ReportDiscountRowDto>>> DiscountsAsync(ReportQuery query);

        Task<ReportResult<ReportInventoryDto>> InventoryAsync(ReportQuery query);

        Task<ReportFile> ExportAsync(string tab, ReportQuery query, int? productId);
    }
}
