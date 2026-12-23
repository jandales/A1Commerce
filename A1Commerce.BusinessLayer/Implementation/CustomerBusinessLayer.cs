using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CustomerBusinessLayer : BaseBusinessLayer<Customer>, ICustomerBusinessLayer
    {
        public CustomerBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        public override Task AddAsync(Customer entity) =>
            throw new BusinessRuleException("A customer needs a password. Use POST /api/Customer/create.").WithKey("customers.use_create");

        public override async Task UpdateSync(Customer entity)
        {
            var existing = await _dbSet.FirstOrDefaultAsync(c => c.id == entity.id)
                ?? throw NotFoundException.ForEntity(nameof(Customer));

            _context.Entry(existing).Property(c => c.intConcurrencyId).OriginalValue = entity.intConcurrencyId;

            existing.Name = entity.Name;
            existing.Email = entity.Email;
            existing.NormalizedEmail = entity.Email.Trim().ToUpperInvariant();
            existing.Phone = entity.Phone;
            existing.IsActive = entity.IsActive;

            await _context.SaveChangesAsync();
        }

        public async Task<CustomerProfile> GetMeAsync(int customerId)
        {
            var customer = await LoadAsync(customerId);
            return ToProfile(customer, await IsVerifiedAsync(customer));
        }

        public async Task<CustomerProfile> UpdateMeAsync(int customerId, UpdateCustomerRequest request)
        {
            var customer = await LoadAsync(customerId);

            customer.Name = request.Name.Trim();
            customer.Phone = Clean(request.Phone);

            ReplaceAddresses(customer, request.Addresses);

            await _context.SaveChangesAsync();
            return ToProfile(customer, await IsVerifiedAsync(customer));
        }

        public async Task<List<CustomerAddressDto>> GetAddressesAsync(int customerId)
        {
            var customer = await LoadAnyAsync(customerId);
            return ToDtos(customer);
        }

        public async Task<List<CustomerAddressDto>> SaveAddressesAsync(int customerId, List<CustomerAddressDto> addresses)
        {
            var customer = await LoadAnyAsync(customerId);

            ReplaceAddresses(customer, addresses);

            await _context.SaveChangesAsync();
            return ToDtos(customer);
        }

        private async Task<Customer> LoadAnyAsync(int customerId) =>
            await _dbSet.Include(c => c.Addresses).FirstOrDefaultAsync(c => c.id == customerId)
                ?? throw NotFoundException.ForEntity(nameof(Customer));

        private void ReplaceAddresses(Customer customer, List<CustomerAddressDto> addresses)
        {
            _context.CustomerAddresses.RemoveRange(customer.Addresses);
            customer.Addresses.Clear();

            var defaultAt = addresses.FindIndex(a => a.IsDefault);
            if (defaultAt < 0 && addresses.Count > 0)
                defaultAt = 0;

            for (var i = 0; i < addresses.Count; i++)
            {
                var a = addresses[i];
                customer.Addresses.Add(new CustomerAddress
                {
                    Label = Clean(a.Label),
                    Line1 = a.Line1.Trim(),
                    Line2 = Clean(a.Line2),
                    City = a.City.Trim(),
                    State = Clean(a.State),
                    PostalCode = Clean(a.PostalCode),
                    Country = a.Country.Trim(),
                    IsDefault = i == defaultAt
                });
            }
        }

        private static List<CustomerAddressDto> ToDtos(Customer c) => c.Addresses
            .OrderByDescending(a => a.IsDefault).ThenBy(a => a.id)
            .Select(a => new CustomerAddressDto
            {
                Label = a.Label, Line1 = a.Line1, Line2 = a.Line2, City = a.City, State = a.State,
                PostalCode = a.PostalCode, Country = a.Country, IsDefault = a.IsDefault
            })
            .ToList();

        private async Task<Customer> LoadAsync(int customerId) =>
            await _dbSet.Include(c => c.Addresses).FirstOrDefaultAsync(c => c.id == customerId && c.IsActive)
                ?? throw new UnauthorizedException();

        private Task<bool> IsVerifiedAsync(Customer c) =>
            _context.CustomerEmailVerificationTokens.AnyAsync(t => t.CustomerId == c.id && t.UsedAt != null);

        private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static CustomerProfile ToProfile(Customer c, bool verified) => new()
        {
            Id = c.id,
            Name = c.Name,
            Email = c.Email,
            EmailVerified = verified,
            Phone = c.Phone,
            Addresses = c.Addresses
                .OrderByDescending(a => a.IsDefault).ThenBy(a => a.id)
                .Select(a => new CustomerAddressDto
                {
                    Label = a.Label, Line1 = a.Line1, Line2 = a.Line2, City = a.City, State = a.State,
                    PostalCode = a.PostalCode, Country = a.Country, IsDefault = a.IsDefault
                })
                .ToList()
        };
    }
}
