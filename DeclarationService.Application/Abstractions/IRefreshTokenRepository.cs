namespace DeclarationService.Application.Abstractions;

public interface IRefreshTokenRepository
{
    Task<string> CreateAsync(Guid userId, DateTime expiresAtUtc, CancellationToken ct);
    Task<(bool IsValid, Guid UserId)> ValidateAsync(string token, CancellationToken ct);
    Task RevokeAsync(string token, CancellationToken ct);
    Task RevokeAllForUserAsync(Guid userId, CancellationToken ct);
}
