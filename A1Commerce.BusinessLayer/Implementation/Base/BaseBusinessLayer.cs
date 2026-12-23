using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.BusinessLayer.Extensions;
using A1Commerce.BusinessLayer.Parameters;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Exceptions;
using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation.Base
{
    public class BaseBusinessLayer<T> : IBusinessLayer<T> where T : class
    {
        protected readonly I25DbContext _context;
        protected readonly DbSet<T> _dbSet;
        protected readonly ICurrentUser _currentUser;

        public BaseBusinessLayer(IRepository db, ICurrentUser currentUser)
        {
            _context = db.Context;
            _dbSet = db.GetQuery<T>();
            _currentUser = currentUser;
        }

        public virtual async Task AddAsync(T entity)
        {
           await _dbSet.AddAsync(entity);
           await SaveAsync(entity);
        }

        public virtual async Task UpdateSync(T entity)
        {
            var existing = await _dbSet.FindAsync(FindPrimaryKey(entity));

            if (existing == null)
            {
                throw NotFoundException.ForEntity(typeof(T).Name);
            }

            _context.Entry(existing).CurrentValues.SetValues(entity);

            await SaveAsync(entity);
        }
        public virtual async Task SaveAsync(T entity)
        {   
            await _context.SaveChangesAsync();
        }


        public virtual async Task<T?> GetByIdAsync(int id)
        {
            return await _dbSet.FindAsync(id);        
        }       

        public virtual async Task<IEnumerable<T>> GetAllAsync()
        {           
            return await _dbSet.ToListAsync();
        }

        public virtual async Task DeleteAsync(T entity)
        {          
            var model = await _dbSet.FindAsync(FindPrimaryKey(entity));
            if (model != null)
            {
                _dbSet.Remove(model);
                await SaveAsync(entity);
            } 
        }  

        public async Task<bool> ExecuteStoredProcedureAsync(string procedureName,  params SqlParameter[] parameters)
        {
            // Errors (including RAISERROR/THROW from the procedure) bubble up to
            // GlobalExceptionHandler, which logs them and maps them to an ApiResponse.
            var parameterNames = string.Join(", ",
                parameters.Select(p => $"@{p.ParameterName.TrimStart('@')}"));

            var sql = $"EXEC {procedureName} {parameterNames}";

            await _context.Database.ExecuteSqlRawAsync(sql, parameters);

            return true;
        }
        private object?[] FindPrimaryKey(T entity)
        {
            var entityType = _context.Model.FindEntityType(typeof(T));

            var primaryKey = entityType?.FindPrimaryKey()
                ?? throw new InvalidOperationException(
                    $"{typeof(T).Name} does not have a primary key.");

            return primaryKey.Properties
                .Select(property =>
                    _context.Entry(entity)
                        .Property(property.Name).CurrentValue)
                .ToArray();
        }

        public virtual async Task<GetResponse> GetAsync(GetRequest request)
        {
            IQueryable<T> query = ListQuery();

            if (request?.Filters != null && request.Filters.Any())
            {
                query = query.Filter(request.Filters);
            }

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

            // Count after filtering, before Skip/Take.
            var totalCount = await query.CountAsync();

            // Skip/Take needs a stable order; fall back to the primary key.
            if (request.Sorts?.Any() != true)
                query = query.Sort(DefaultSort());

            var data = await query.Paginate(page, pageSize).ToListAsync();

            return new GetResponse
            {
                Success = true,
                Message = "Records retrieved successfully.",
                MessageKey = "messages.retrieved_many",
                Data = data,
                Pagination = PaginationMeta.Create(page, pageSize, totalCount)
            };
        }

        /// <summary>The query GetAsync filters, sorts and pages. Override to include related data in lists.</summary>
        protected virtual IQueryable<T> ListQuery() => _dbSet;

        private IEnumerable<GetSort> DefaultSort()
        {
            var keyProperties = _context.Model.FindEntityType(typeof(T))?
                .FindPrimaryKey()?
                .Properties;

            return keyProperties?.Select(p => new GetSort { Column = p.Name })
                ?? Enumerable.Empty<GetSort>();
        }
    }
}
