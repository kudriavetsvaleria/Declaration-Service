using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfEmailVerificationTokenRepository : IEmailVerificationTokenRepository
{
    private readonly AppDbContext _db;

    public EfEmailVerificationTokenRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(EmailVerificationToken token, CancellationToken ct)
    {
        var entity = new EmailVerificationTokenEntity
        {
            Id = token.Id,
            UserId = token.UserId,
            Token = token.Token,
            ExpiresAtUtc = token.ExpiresAtUtc,
            CreatedAtUtc = token.CreatedAtUtc
        };
        _db.EmailVerificationTokens.Add(entity);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<EmailVerificationToken?> GetByTokenAsync(string token, CancellationToken ct)
    {
        var entity = await _db.EmailVerificationTokens.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Token == token, ct);

        return entity is null ? null : new EmailVerificationToken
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
        await _db.EmailVerificationTokens
            .Where(t => t.UserId == userId)
            .ExecuteDeleteAsync(ct);
    }
}
