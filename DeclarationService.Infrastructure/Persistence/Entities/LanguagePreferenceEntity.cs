namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность языковых настроек в базе данных
/// </summary>
public class LanguagePreferenceEntity
{
    public Guid LanguageId { get; set; }
    public Guid UserId { get; set; }
    public string LanguageCode { get; set; } = default!;
    public bool IsDefault { get; set; }

    // Навигационные свойства
    public UserEntity? User { get; set; }
}

