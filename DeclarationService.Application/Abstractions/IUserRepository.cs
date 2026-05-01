using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public interface IUserRepository
{
    Task<User> AddAsync(User user, CancellationToken ct);
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct);
    Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken ct);
    Task<User?> GetByEmailVerificationTokenAsync(string token, CancellationToken ct);
    Task<User?> GetByPasswordResetTokenAsync(string token, CancellationToken ct);
    Task UpdateAsync(User user, CancellationToken ct);
    Task<IReadOnlyList<User>> ListAllAsync(CancellationToken ct);
}

