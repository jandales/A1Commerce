using System.Reflection;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using A1Commerce.Web.Controllers;
using A1Commerce.Web.Validator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Customers
{
    [Collection(DatabaseCollection.Name)]
    public class CustomerTests
    {
        private readonly DatabaseFixture _db;

        public CustomerTests(DatabaseFixture db) => _db = db;

        private async Task<Customer> NewCustomerAsync()
        {
            await using var context = _db.CreateContext();
            var id = Guid.NewGuid().ToString("N")[..10];
            var customer = new Customer { Name = "Before", Email = $"c{id}@test.local", NormalizedEmail = $"C{id}@TEST.LOCAL", PasswordHash = "x" };
            context.Customers.Add(customer);
            await context.SaveChangesAsync();
            return customer;
        }

        private static CustomerAddressDto Address(string line1, bool isDefault = false) =>
            new() { Line1 = line1, City = "Lima", Country = "Peru", IsDefault = isDefault };

        [Fact]
        public async Task Update_saves_name_phone_and_replaces_addresses_with_one_default()
        {
            var customer = await NewCustomerAsync();

            await using (var context = _db.CreateContext())
            {
                var layer = new CustomerBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));
                await layer.UpdateMeAsync(customer.id, new UpdateCustomerRequest
                {
                    Name = " After ", Phone = " 555 ",
                    Addresses = { Address("A"), Address("B", isDefault: true), Address("C", isDefault: true) }
                });
            }

            await using (var context = _db.CreateContext())
            {
                var layer = new CustomerBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));
                var profile = await layer.GetMeAsync(customer.id);

                Assert.Equal("After", profile.Name);
                Assert.Equal("555", profile.Phone);
                Assert.False(profile.EmailVerified);
                Assert.Equal(3, profile.Addresses.Count);
                Assert.Equal(1, profile.Addresses.Count(a => a.IsDefault));
                Assert.Equal("B", profile.Addresses[0].Line1);

                var saved = await layer.UpdateMeAsync(customer.id, new UpdateCustomerRequest { Name = "After", Addresses = { Address("Only") } });
                Assert.Single(saved.Addresses);
                Assert.True(saved.Addresses[0].IsDefault);
            }
        }

        [Fact]
        public async Task A_customer_only_changes_their_own_record()
        {
            var one = await NewCustomerAsync();
            var two = await NewCustomerAsync();

            await using var context = _db.CreateContext();
            var layer = new CustomerBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));
            await layer.UpdateMeAsync(one.id, new UpdateCustomerRequest { Name = "One", Addresses = { Address("One street") } });

            var other = await layer.GetMeAsync(two.id);
            Assert.Empty(other.Addresses);
            Assert.Equal("Before", other.Name);
        }

        [Fact]
        public async Task Verified_once_a_verification_token_is_used()
        {
            var customer = await NewCustomerAsync();

            await using var context = _db.CreateContext();
            var layer = new CustomerBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));
            Assert.False((await layer.GetMeAsync(customer.id)).EmailVerified);

            context.CustomerEmailVerificationTokens.Add(new CustomerEmailVerificationToken
            {
                CustomerId = customer.id, TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = DateTime.UtcNow.AddHours(1), UsedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();

            Assert.True((await layer.GetMeAsync(customer.id)).EmailVerified);
        }

        [Fact]
        public async Task Unknown_or_inactive_customer_is_unauthorized()
        {
            var customer = await NewCustomerAsync();
            await using var context = _db.CreateContext();
            await context.Customers.Where(c => c.id == customer.id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false));
            var layer = new CustomerBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));

            await Assert.ThrowsAsync<UnauthorizedException>(() => layer.GetMeAsync(int.MaxValue));
            await Assert.ThrowsAsync<UnauthorizedException>(() => layer.GetMeAsync(customer.id));
        }

        [Fact]
        public async Task Email_is_unique_ignoring_case()
        {
            var customer = await NewCustomerAsync();
            await using var context = _db.CreateContext();
            context.Customers.Add(new Customer { Name = "Dup", Email = customer.Email, NormalizedEmail = customer.NormalizedEmail, PasswordHash = "x" });

            await Assert.ThrowsAnyAsync<Exception>(() => context.SaveChangesAsync());
        }

        [Fact]
        public void Controller_inherits_the_base_controller_and_is_admin_only_except_the_customer_actions()
        {
            Assert.True(typeof(CustomerController).BaseType == typeof(BaseController<Customer>));
            Assert.Contains(typeof(CustomerController).GetCustomAttributes<AuthorizeAttribute>(inherit: false), a => a.Roles == Roles.Admin);

            var open = typeof(CustomerController)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null)
                .Select(m => m.Name)
                .OrderBy(n => n);

            Assert.Equal(new[] { "ForgotPassword", "GetMe", "Login", "Logout", "Refresh", "Register", "ResendVerification", "ResetPassword", "UpdateMe", "VerifyEmail" }, open);
        }

        [Fact]
        public async Task Admin_update_keeps_the_password_and_adding_a_customer_is_refused()
        {
            var customer = await NewCustomerAsync();
            await using var context = _db.CreateContext();
            var layer = new CustomerBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));

            await layer.UpdateSync(new Customer { id = customer.id, intConcurrencyId = customer.intConcurrencyId, Name = "Renamed", Email = "New@Test.local", IsActive = true });

            await using var check = _db.CreateContext();
            var saved = await check.Customers.SingleAsync(c => c.id == customer.id);
            Assert.Equal("Renamed", saved.Name);
            Assert.Equal("NEW@TEST.LOCAL", saved.NormalizedEmail);
            Assert.Equal("x", saved.PasswordHash);

            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.AddAsync(new Customer { Name = "N", Email = "n@test.local" }));
        }

        [Fact]
        public void Validator_requires_name_and_address_parts_and_caps_the_address_count()
        {
            var validator = new UpdateCustomerRequestValidator();

            Assert.False(validator.Validate(new UpdateCustomerRequest { Name = "" }).IsValid);
            Assert.False(validator.Validate(new UpdateCustomerRequest { Name = "N", Addresses = { new CustomerAddressDto { Line1 = "x" } } }).IsValid);
            Assert.True(validator.Validate(new UpdateCustomerRequest { Name = "N", Addresses = { Address("x") } }).IsValid);

            var many = new UpdateCustomerRequest { Name = "N" };
            for (var i = 0; i < UpdateCustomerRequestValidator.MaxAddresses + 1; i++) many.Addresses.Add(Address("x"));
            Assert.False(validator.Validate(many).IsValid);
        }
    }
}
