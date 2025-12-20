namespace DeclarationService.Domain.Entities;

/// <summary>
/// Настройки языка для пользователя
/// </summary>
public class LanguagePreference
{
    public Guid LanguageId { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string LanguageCode { get; set; } = string.Empty; // Например, "en", "uk", "pl"
    public bool IsDefault { get; set; } = false; // Язык по умолчанию

    // Навигационные свойства
    public User? User { get; set; }
}

