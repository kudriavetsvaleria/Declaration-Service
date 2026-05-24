using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public interface IPasswordResetTokenRepository
{
    Task AddAsync(PasswordResetToken token, CancellationToken ct);
    Task<PasswordResetToken?> GetByTokenAsync(string token, CancellationToken ct);
    Task DeleteByUserIdAsync(Guid userId, CancellationToken ct);
}
