using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Infrastructure.Auth;
using A1Commerce.Web.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace A1Commerce.Web.Customers
{
    public sealed class CustomerJwtTokenService : ICustomerTokenService
    {
        private readonly AuthOptions _auth;
        private readonly CustomerOptions _options;
        private readonly JwtSigningKey _key;
        private readonly JsonWebTokenHandler _handler = new();

        public CustomerJwtTokenService(IOptions<AuthOptions> auth, IOptions<CustomerOptions> options, JwtSigningKey key)
        {
            _auth = auth.Value;
            _options = options.Value;
            _key = key;
        }

        public CustomerAccessToken Create(int customerId, string name, string email)
        {
            var now = DateTime.UtcNow;
            var expires = now.AddMinutes(_options.AccessTokenMinutes);

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = _auth.Jwt.Issuer,
                Audience = _options.Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = expires,
                SigningCredentials = new SigningCredentials(_key.Key, SecurityAlgorithms.HmacSha256),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = customerId.ToString(),
                    ["email"] = email,
                    ["name"] = name,
                    ["jti"] = Guid.NewGuid().ToString("N")
                }
            };

            return new CustomerAccessToken(_handler.CreateToken(descriptor), expires);
        }
    }
}
