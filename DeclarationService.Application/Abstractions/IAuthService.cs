using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public record AuthTokens(string AccessToken, string RefreshToken);

public interface IAuthService
{
    Task<AuthTokens> RegisterAsync(string username, string password, string firstName, string lastName, CancellationToken ct);
    Task<AuthTokens?> LoginAsync(string username, string password, CancellationToken ct);
    Task<AuthTokens> GoogleAuthAsync(string idToken, CancellationToken ct);
    Task<AuthTokens?> RefreshAsync(string refreshToken, CancellationToken ct);
    Task<bool> ValidateTokenAsync(string token, CancellationToken ct);
    Task<User?> GetUserFromTokenAsync(string token, CancellationToken ct);
    Task<bool> ConfirmEmailAsync(string email, CancellationToken ct);
    Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword, CancellationToken ct);
    Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct);

    // Email verification via token
    Task SendVerificationEmailAsync(Guid userId, CancellationToken ct);
    Task<bool> VerifyEmailByTokenAsync(string token, CancellationToken ct);

    // Password reset
    Task<bool> ForgotPasswordAsync(string email, CancellationToken ct);
    Task<bool> ResetPasswordAsync(string token, string newPassword, CancellationToken ct);
}
