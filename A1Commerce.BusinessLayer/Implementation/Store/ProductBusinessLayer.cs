using A1Commerce.BusinessLayer.Extensions;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.BusinessLayer.Parameters;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation.Store
{
    public class ProductBusinessLayer : Implementation.ProductBusinessLayer, IProductBusinessLayer
    {
        public ProductBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        public override async Task<GetResponse> GetAsync(GetRequest request)
        {
            IQueryable<Product> query = _dbSet
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.id))
                .Include(p => p.Attributes.OrderBy(a => a.DisplayOrder).ThenBy(a => a.id))
                    .ThenInclude(a => a.Attribute)
                .Include(p => p.Attributes)
                    .ThenInclude(a => a.Values.OrderBy(v => v.DisplayOrder).ThenBy(v => v.id))
                .Where(p => p.IsActive);

            if (request?.Filters?.Any() == true)
                query = query.Filter(request.Filters);

            if (request?.Sorts?.Any() == true)
                query = query.Sort(request.Sorts);

            if (request?.IsPaged != true)
            {
                return new GetResponse
                {
                    Success = true,
                    Message = "Records retrieved successfully.",
                    MessageKey = "messages.retrieved_many",
                    Data = await query.ToListAsync()
                };
            }

            var page = request.ResolvedPage;
            var pageSize = request.ResolvedPageSize;
            var totalCount = await query.CountAsync();

            if (request.Sorts?.Any() != true)
                query = query.OrderBy(p => p.id);

            return new GetResponse
            {
                Success = true,
                Message = "Records retrieved successfully.",
                MessageKey = "messages.retrieved_many",
                Data = await query.Paginate(page, pageSize).ToListAsync(),
                Pagination = PaginationMeta.Create(page, pageSize, totalCount)
            };
        }

        public override async Task<Product?> GetByIdAsync(int id)
        {
            return await _dbSet
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.id))
                .Include(p => p.Attributes.OrderBy(a => a.DisplayOrder).ThenBy(a => a.id))
                    .ThenInclude(a => a.Attribute)
                .Include(p => p.Attributes)
                    .ThenInclude(a => a.Values.OrderBy(v => v.DisplayOrder).ThenBy(v => v.id))
                .FirstOrDefaultAsync(p => p.id == id);
        }
    }
}
