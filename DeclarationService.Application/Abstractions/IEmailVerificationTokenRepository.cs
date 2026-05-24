using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public interface IEmailVerificationTokenRepository
{
    Task AddAsync(EmailVerificationToken token, CancellationToken ct);
    Task<EmailVerificationToken?> GetByTokenAsync(string token, CancellationToken ct);
    Task DeleteByUserIdAsync(Guid userId, CancellationToken ct);
}
