using DeclarationService.Application.Abstractions;

namespace DeclarationService.Application.Services;

public class LanguagePreferenceService : ILanguagePreferenceService
{
    private static readonly HashSet<string> SupportedLanguages =
        new(StringComparer.OrdinalIgnoreCase) { "uk", "en", "pl", "de", "bg", "fr", "es" };

    private readonly ILanguagePreferenceRepository _repository;

    public LanguagePreferenceService(ILanguagePreferenceRepository repository)
    {
        _repository = repository;
    }

    public async Task<string?> GetDefaultLanguageAsync(Guid userId, CancellationToken ct)
    {
        var pref = await _repository.GetDefaultAsync(userId, ct);
        return pref?.LanguageCode;
    }

    public async Task SetDefaultLanguageAsync(Guid userId, string languageCode, CancellationToken ct)
    {
        if (!SupportedLanguages.Contains(languageCode))
            throw new ArgumentException($"Unsupported language code: {languageCode}");

        await _repository.UpsertDefaultAsync(userId, languageCode.ToLowerInvariant(), ct);
    }
}
