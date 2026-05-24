using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence.Repositories;

public class EfLanguagePreferenceRepository : ILanguagePreferenceRepository
{
    private readonly AppDbContext _db;

    public EfLanguagePreferenceRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<LanguagePreference?> GetDefaultAsync(Guid userId, CancellationToken ct)
    {
        var entity = await _db.LanguagePreferences.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.IsDefault, ct);

        if (entity is null) return null;

        return new LanguagePreference
        {
            LanguageId   = entity.LanguageId,
            UserId       = entity.UserId,
            LanguageCode = entity.LanguageCode,
            IsDefault    = entity.IsDefault,
        };
    }

    public async Task UpsertDefaultAsync(Guid userId, string languageCode, CancellationToken ct)
    {
        var entity = await _db.LanguagePreferences
            .FirstOrDefaultAsync(x => x.UserId == userId && x.IsDefault, ct);

        if (entity is null)
        {
            _db.LanguagePreferences.Add(new LanguagePreferenceEntity
            {
                LanguageId   = Guid.NewGuid(),
                UserId       = userId,
                LanguageCode = languageCode,
                IsDefault    = true,
            });
        }
        else
        {
            entity.LanguageCode = languageCode;
        }

        await _db.SaveChangesAsync(ct);
    }
}
