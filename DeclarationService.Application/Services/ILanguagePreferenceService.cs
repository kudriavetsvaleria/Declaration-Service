namespace DeclarationService.Application.Services;

public interface ILanguagePreferenceService
{
    Task<string?> GetDefaultLanguageAsync(Guid userId, CancellationToken ct);
    Task SetDefaultLanguageAsync(Guid userId, string languageCode, CancellationToken ct);
}
