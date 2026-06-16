using DeclarationService.Application.Auth;

namespace DeclarationService.Application.Abstractions;

public interface IAuthService
{
    // Auth operations — all return AuthResult so callers never need a second DB round-trip.
    Task<AuthResult> RegisterAsync(string username, string password, string firstName, string lastName, CancellationToken ct);
    Task<AuthResult?> LoginAsync(string username, string password, CancellationToken ct);
    Task<AuthResult> GoogleAuthAsync(string idToken, CancellationToken ct);
    Task<AuthResult?> RefreshAsync(string refreshToken, CancellationToken ct);

    // Token lifecycle
    Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct);

    // Profile mutations
    Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword, CancellationToken ct);

}
