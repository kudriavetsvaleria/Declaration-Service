using DeclarationService.Application.Abstractions;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly AppDbContext _db;

    public EfRefreshTokenRepository(AppDbContext db) => _db = db;

    public async Task<string> CreateAsync(Guid userId, DateTime expiresAtUtc, CancellationToken ct)
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToHexString(tokenBytes).ToLowerInvariant();

        _db.RefreshTokens.Add(new RefreshTokenEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Token = token,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);
        return token;
    }

    public async Task<(bool IsValid, Guid UserId)> ValidateAsync(string token, CancellationToken ct)
    {
        var entity = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == token, ct);

        if (entity is null || !entity.IsActive)
            return (false, Guid.Empty);

        return (true, entity.UserId);
    }

    public async Task RevokeAsync(string token, CancellationToken ct)
    {
        var entity = await _db.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == token, ct);

        if (entity is not null)
        {
            entity.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct)
    {
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAtUtc == null)
            .ToListAsync(ct);

        foreach (var t in tokens)
            t.RevokedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
    }
}
