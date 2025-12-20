using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public interface IAuthService
{
    Task<string> RegisterAsync(string email, string password, string firstName, string lastName, CancellationToken ct);
    Task<string?> LoginAsync(string email, string password, CancellationToken ct);
    Task<bool> ValidateTokenAsync(string token, CancellationToken ct);
    Task<User?> GetUserFromTokenAsync(string token, CancellationToken ct);
    Task<bool> ConfirmEmailAsync(string email, CancellationToken ct);
    Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword, CancellationToken ct);
}

