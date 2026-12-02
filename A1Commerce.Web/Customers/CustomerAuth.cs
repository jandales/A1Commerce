using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Infrastructure.Auth;
using A1Commerce.Web.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace A1Commerce.Web.Customers
{
    public static class CustomerAuth
    {
        public const string Scheme = "Customer";

        public static IServiceCollection AddCustomerAuth(this IServiceCollection services, IConfiguration configuration)
        {
            services.Configure<CustomerOptions>(configuration.GetSection(CustomerOptions.SectionName));
            services.AddSingleton<ICustomerTokenService, CustomerJwtTokenService>();

            services.AddAuthentication().AddJwtBearer(Scheme);

            services.AddOptions<JwtBearerOptions>(Scheme)
                .Configure<JwtSigningKey, IOptions<AuthOptions>, IOptions<CustomerOptions>>((bearer, key, auth, customers) =>
                {
                    bearer.MapInboundClaims = false;
                    bearer.RequireHttpsMetadata = false;
                    bearer.SaveToken = false;

                    bearer.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = key.Key,
                        RequireSignedTokens = true,
                        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                        ValidateIssuer = true,
                        ValidIssuer = auth.Value.Jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = customers.Value.Audience,
                        ValidateLifetime = true,
                        RequireExpirationTime = true,
                        ClockSkew = TimeSpan.FromSeconds(30),
                        NameClaimType = "name"
                    };
                });

            return services;
        }
    }
}
