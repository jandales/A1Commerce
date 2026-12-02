using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface ICustomerAccountService
    {
        Task<CustomerRegistered> RegisterAsync(RegisterCustomerRequest request, CancellationToken cancellationToken = default);
        Task<CustomerSummary> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default);
        Task<CustomerSession> LoginAsync(LoginCustomerRequest request, CancellationToken cancellationToken = default);
        Task<CustomerSession> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);
        Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
        Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default);
        Task ResetPasswordAsync(ResetCustomerPasswordRequest request, CancellationToken cancellationToken = default);
        Task VerifyEmailAsync(VerifyCustomerEmailRequest request, CancellationToken cancellationToken = default);
        Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default);
    }
}
