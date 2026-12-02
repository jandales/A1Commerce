using System.Net;
using System.Security.Cryptography;
using System.Text;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Core.Localization;
using A1Commerce.Core.Mail;
using A1Commerce.Infrastructure;
using A1Commerce.Infrastructure.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CustomerAccountService : ICustomerAccountService
    {
        private static readonly PasswordHasher<Customer> Hasher = new();
        private static readonly string DummyHash = Hasher.HashPassword(new Customer(), Guid.NewGuid().ToString("N"));

        private readonly I25DbContext _db;
        private readonly ICustomerTokenService _tokens;
        private readonly PasswordService _passwords;
        private readonly IMailer _mailer;
        private readonly ITranslator _translator;
        private readonly CustomerOptions _options;

        public CustomerAccountService(IRepository repository, ICustomerTokenService tokens, PasswordService passwords, IMailer mailer, ITranslator translator, IOptions<CustomerOptions> options)
        {
            _db = repository.Context;
            _tokens = tokens;
            _passwords = passwords;
            _mailer = mailer;
            _translator = translator;
            _options = options.Value;
        }

        public async Task<CustomerRegistered> RegisterAsync(RegisterCustomerRequest request, CancellationToken cancellationToken = default)
        {
            var email = request.Email.Trim();
            _passwords.EnsureStrong(request.Password, email);

            if (await _db.Customers.AnyAsync(c => c.NormalizedEmail == Normalize(email), cancellationToken))
                throw new ConflictException("An account with this email already exists.").WithKey("customers.email_taken");

            var customer = new Customer { Name = request.Name.Trim(), Email = email, NormalizedEmail = Normalize(email), IsSigned = true };
            customer.PasswordHash = Hasher.HashPassword(customer, request.Password);

            _db.Customers.Add(customer);
            await _db.SaveChangesAsync(cancellationToken);

            if (_options.RequireEmailVerification)
            {
                await SendVerificationAsync(customer, cancellationToken);
                return new CustomerRegistered { EmailVerificationRequired = true };
            }

            return new CustomerRegistered { Session = await IssueAsync(customer, Guid.NewGuid(), cancellationToken) };
        }

        public async Task<CustomerSummary> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default)
        {
            var email = request.Email.Trim();

            if (await _db.Customers.AnyAsync(c => c.NormalizedEmail == Normalize(email), cancellationToken))
                throw new ConflictException("An account with this email already exists.").WithKey("customers.email_taken");

            var customer = new Customer
            {
                Name = request.Name.Trim(),
                Email = email,
                NormalizedEmail = Normalize(email),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                IsActive = request.IsActive
            };
            customer.PasswordHash = Hasher.HashPassword(customer, NewToken());

            _db.Customers.Add(customer);
            await _db.SaveChangesAsync(cancellationToken);

            await SendPasswordLinkAsync(customer, invite: true, cancellationToken);

            return new CustomerSummary { Id = customer.id, Name = customer.Name, Email = customer.Email };
        }

        public async Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default)
        {
            var customer = await FindByEmailAsync(email, cancellationToken);

            if (customer is { IsActive: true })
                await SendPasswordLinkAsync(customer, invite: false, cancellationToken);
        }

        public async Task ResetPasswordAsync(ResetCustomerPasswordRequest request, CancellationToken cancellationToken = default)
        {
            var customer = await FindByEmailAsync(request.Email, cancellationToken);

            if (customer == null || string.IsNullOrWhiteSpace(request.Token))
                throw InvalidResetToken();

            _passwords.EnsureStrong(request.NewPassword, customer.Email);

            var hash = Hash(request.Token.Trim());
            var now = DateTime.UtcNow;

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            var used = await _db.CustomerPasswordResetTokens
                .Where(t => t.CustomerId == customer.id && t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

            if (used == 0)
                throw InvalidResetToken();

            customer.PasswordHash = Hasher.HashPassword(customer, request.NewPassword);

            if (!await IsVerifiedAsync(customer, cancellationToken))
            {
                _db.CustomerEmailVerificationTokens.Add(new CustomerEmailVerificationToken
                {
                    CustomerId = customer.id,
                    TokenHash = Hash(NewToken()),
                    ExpiresAt = now,
                    UsedAt = now
                });
            }

            await _db.SaveChangesAsync(cancellationToken);

            await _db.CustomerRefreshTokens
                .Where(t => t.CustomerId == customer.id && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        public async Task<CustomerSession> LoginAsync(LoginCustomerRequest request, CancellationToken cancellationToken = default)
        {
            var customer = await FindByEmailAsync(request.Email, cancellationToken);

            if (customer == null)
            {
                Hasher.VerifyHashedPassword(new Customer(), DummyHash, request.Password);
                throw InvalidCredentials();
            }

            if (Hasher.VerifyHashedPassword(customer, customer.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
                throw InvalidCredentials();

            if (!customer.IsActive)
                throw (UnauthorizedException)new UnauthorizedException("This account is disabled.").WithKey("auth.account_disabled");

            if (_options.RequireEmailVerification && !await IsVerifiedAsync(customer, cancellationToken))
                throw new ForbiddenException("Verify your email address first. Check your inbox for the link.").WithKey("customers.email_not_verified");

            return await IssueAsync(customer, Guid.NewGuid(), cancellationToken);
        }

        public async Task<CustomerSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                throw InvalidRefresh();

            var hash = Hash(refreshToken.Trim());
            var stored = await _db.CustomerRefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

            if (stored == null)
                throw InvalidRefresh();

            var now = DateTime.UtcNow;

            if (stored.UsedAt != null || stored.RevokedAt != null)
            {
                await RevokeFamilyAsync(stored.FamilyId, now, cancellationToken);
                throw InvalidRefresh();
            }

            if (stored.ExpiresAt <= now)
                throw InvalidRefresh();

            var customer = await _db.Customers.FirstOrDefaultAsync(c => c.id == stored.CustomerId, cancellationToken);

            if (customer == null || !customer.IsActive)
            {
                await RevokeFamilyAsync(stored.FamilyId, now, cancellationToken);
                throw InvalidRefresh();
            }

            var claimed = await _db.CustomerRefreshTokens
                .Where(t => t.id == stored.id && t.UsedAt == null && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

            if (claimed == 0)
            {
                await RevokeFamilyAsync(stored.FamilyId, now, cancellationToken);
                throw InvalidRefresh();
            }

            return await IssueAsync(customer, stored.FamilyId, cancellationToken);
        }

        public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return;

            var hash = Hash(refreshToken.Trim());
            var familyId = await _db.CustomerRefreshTokens.AsNoTracking()
                .Where(t => t.TokenHash == hash)
                .Select(t => (Guid?)t.FamilyId)
                .FirstOrDefaultAsync(cancellationToken);

            if (familyId != null)
                await RevokeFamilyAsync(familyId.Value, DateTime.UtcNow, cancellationToken);
        }

        public async Task VerifyEmailAsync(VerifyCustomerEmailRequest request, CancellationToken cancellationToken = default)
        {
            var customer = await FindByEmailAsync(request.Email, cancellationToken);

            if (customer == null || string.IsNullOrWhiteSpace(request.Token))
                throw InvalidVerifyToken();

            var hash = Hash(request.Token.Trim());
            var now = DateTime.UtcNow;

            var used = await _db.CustomerEmailVerificationTokens
                .Where(t => t.CustomerId == customer.id && t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

            if (used == 0)
                throw InvalidVerifyToken();
        }

        public async Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default)
        {
            var customer = await FindByEmailAsync(email, cancellationToken);

            if (customer is { IsActive: true } && !await IsVerifiedAsync(customer, cancellationToken))
                await SendVerificationAsync(customer, cancellationToken);
        }

        private static string Normalize(string email) => email.Trim().ToUpperInvariant();

        private Task<Customer?> FindByEmailAsync(string email, CancellationToken cancellationToken)
        {
            var normalized = Normalize(email ?? string.Empty);
            return _db.Customers.FirstOrDefaultAsync(c => c.NormalizedEmail == normalized, cancellationToken);
        }

        private Task<bool> IsVerifiedAsync(Customer c, CancellationToken cancellationToken) =>
            _db.CustomerEmailVerificationTokens.AnyAsync(t => t.CustomerId == c.id && t.UsedAt != null, cancellationToken);

        private async Task<CustomerSession> IssueAsync(Customer customer, Guid familyId, CancellationToken cancellationToken)
        {
            var refresh = NewToken();
            var refreshExpires = DateTime.UtcNow.AddDays(_options.RefreshTokenDays);

            _db.CustomerRefreshTokens.Add(new CustomerRefreshToken
            {
                CustomerId = customer.id,
                TokenHash = Hash(refresh),
                FamilyId = familyId,
                ExpiresAt = refreshExpires
            });

            await _db.SaveChangesAsync(cancellationToken);

            var access = _tokens.Create(customer.id, customer.Name, customer.Email);

            return new CustomerSession
            {
                AccessToken = access.Token,
                AccessTokenExpiresAt = access.ExpiresAtUtc,
                RefreshToken = refresh,
                RefreshTokenExpiresAt = refreshExpires,
                Customer = new CustomerSummary { Id = customer.id, Name = customer.Name, Email = customer.Email }
            };
        }

        private Task<int> RevokeFamilyAsync(Guid familyId, DateTime now, CancellationToken cancellationToken) =>
            _db.CustomerRefreshTokens
                .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        private async Task SendVerificationAsync(Customer customer, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;

            await _db.CustomerEmailVerificationTokens
                .Where(t => t.CustomerId == customer.id && t.UsedAt == null && t.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, now), cancellationToken);

            var token = NewToken();

            _db.CustomerEmailVerificationTokens.Add(new CustomerEmailVerificationToken
            {
                CustomerId = customer.id,
                TokenHash = Hash(token),
                ExpiresAt = now.AddMinutes(_options.VerifyTokenMinutes)
            });

            await _db.SaveChangesAsync(cancellationToken);

            _mailer.Queue(BuildEmail(customer, token));
        }

        private EmailMessage BuildEmail(Customer customer, string token)
        {
            var link = string.IsNullOrWhiteSpace(_options.VerifyEmailUrl)
                ? null
                : _options.VerifyEmailUrl
                    .Replace("{token}", Uri.EscapeDataString(token))
                    .Replace("{email}", Uri.EscapeDataString(customer.Email));

            var values = new { name = customer.Name, hours = Math.Max(1, (int)Math.Round(_options.VerifyTokenMinutes / 60)) };

            var intro = _translator.Get("customers.verify_email_intro", values);
            var action = _translator.Get(link != null ? "customers.verify_email_link" : "customers.verify_email_token", values);
            var ignore = _translator.Get("customers.verify_email_ignore", values);
            var subject = _translator.Get("customers.verify_email_subject", values);

            var html = $"<p>{WebUtility.HtmlEncode(intro)}</p>" +
                       (link != null
                           ? $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">{WebUtility.HtmlEncode(action)}</a></p>"
                           : $"<p>{WebUtility.HtmlEncode(action)}</p><p><code>{WebUtility.HtmlEncode(token)}</code></p>") +
                       $"<p>{WebUtility.HtmlEncode(ignore)}</p>";

            var text = $"{intro}\n\n{(link != null ? link : action + "\n" + token)}\n\n{ignore}";

            var message = new EmailMessage { Subject = subject, HtmlBody = html, TextBody = text };
            message.AddTo(customer.Email, customer.Name);
            return message;
        }

        private async Task SendPasswordLinkAsync(Customer customer, bool invite, CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;

            await _db.CustomerPasswordResetTokens
                .Where(t => t.CustomerId == customer.id && t.UsedAt == null && t.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, now), cancellationToken);

            var token = NewToken();
            var lifetime = invite ? TimeSpan.FromDays(_options.InviteTokenDays) : TimeSpan.FromMinutes(_options.ResetTokenMinutes);

            _db.CustomerPasswordResetTokens.Add(new CustomerPasswordResetToken
            {
                CustomerId = customer.id,
                TokenHash = Hash(token),
                ExpiresAt = now.Add(lifetime)
            });

            await _db.SaveChangesAsync(cancellationToken);

            _mailer.Queue(BuildPasswordEmail(customer, token, invite, lifetime));
        }

        private EmailMessage BuildPasswordEmail(Customer customer, string token, bool invite, TimeSpan lifetime)
        {
            var link = string.IsNullOrWhiteSpace(_options.ResetPasswordUrl)
                ? null
                : _options.ResetPasswordUrl
                    .Replace("{token}", Uri.EscapeDataString(token))
                    .Replace("{email}", Uri.EscapeDataString(customer.Email));

            var values = new { name = customer.Name, hours = Math.Max(1, (int)Math.Round(lifetime.TotalHours)) };

            var intro = _translator.Get(invite ? "customers.invite_email_intro" : "customers.reset_email_intro", values);
            var action = _translator.Get(link != null ? "customers.reset_email_link" : "customers.reset_email_token", values);
            var ignore = _translator.Get("customers.reset_email_ignore", values);
            var subject = _translator.Get(invite ? "customers.invite_email_subject" : "customers.reset_email_subject", values);

            var html = $"<p>{WebUtility.HtmlEncode(intro)}</p>" +
                       (link != null
                           ? $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">{WebUtility.HtmlEncode(action)}</a></p>"
                           : $"<p>{WebUtility.HtmlEncode(action)}</p><p><code>{WebUtility.HtmlEncode(token)}</code></p>") +
                       $"<p>{WebUtility.HtmlEncode(ignore)}</p>";

            var text = $"{intro}\n\n{(link != null ? link : action + "\n" + token)}\n\n{ignore}";

            var message = new EmailMessage { Subject = subject, HtmlBody = html, TextBody = text };
            message.AddTo(customer.Email, customer.Name);
            return message;
        }

        private static string NewToken() =>
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        private static UnauthorizedException InvalidCredentials() =>
            (UnauthorizedException)new UnauthorizedException("Invalid email or password.").WithKey("auth.invalid_credentials");

        private static UnauthorizedException InvalidRefresh() =>
            (UnauthorizedException)new UnauthorizedException("The refresh token is invalid or has expired.").WithKey("auth.invalid_refresh");

        private static BusinessRuleException InvalidResetToken() =>
            (BusinessRuleException)new BusinessRuleException("The link is invalid or has expired.").WithKey("customers.reset_invalid");

        private static BusinessRuleException InvalidVerifyToken() =>
            (BusinessRuleException)new BusinessRuleException("The verification link is invalid or has expired.").WithKey("customers.verify_invalid");
    }
}
