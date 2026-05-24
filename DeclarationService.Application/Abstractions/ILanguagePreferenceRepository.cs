using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Abstractions;

public interface ILanguagePreferenceRepository
{
    Task<LanguagePreference?> GetDefaultAsync(Guid userId, CancellationToken ct);
    Task UpsertDefaultAsync(Guid userId, string languageCode, CancellationToken ct);
}
