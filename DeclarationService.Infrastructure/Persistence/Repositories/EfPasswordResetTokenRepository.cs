using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfPasswordResetTokenRepository : IPasswordResetTokenRepository
{
    private readonly AppDbContext _db;

    public EfPasswordResetTokenRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(PasswordResetToken token, CancellationToken ct)
    {
        var entity = new PasswordResetTokenEntity
        {
            Id = token.Id,
            UserId = token.UserId,
            Token = token.Token,
            ExpiresAtUtc = token.ExpiresAtUtc,
            CreatedAtUtc = token.CreatedAtUtc
        };
        _db.PasswordResetTokens.Add(entity);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<PasswordResetToken?> GetByTokenAsync(string token, CancellationToken ct)
    {
        var entity = await _db.PasswordResetTokens.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Token == token, ct);

        return entity is null ? null : new PasswordResetToken
        {
            Id = entity.Id,
            UserId = entity.UserId,
            Token = entity.Token,
            ExpiresAtUtc = entity.ExpiresAtUtc,
            CreatedAtUtc = entity.CreatedAtUtc
        };
    }

    public async Task DeleteByUserIdAsync(Guid userId, CancellationToken ct)
    {
        await _db.PasswordResetTokens
            .Where(t => t.UserId == userId)
            .ExecuteDeleteAsync(ct);
    }
}
