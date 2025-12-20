namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность пользователя в базе данных
/// </summary>
public class UserEntity
{
    public Guid UserId { get; set; }
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public string Email { get; set; } = default!;
    public string PasswordHash { get; set; } = default!;
    public string CountryCode { get; set; } = default!;
    public DateTime? DateOfBirth { get; set; }
    public DateTime RegistrationDate { get; set; }
    public string Role { get; set; } = "User";
    public DateTime? LastLoginAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public bool EmailConfirmed { get; set; } = false;

    // Навигационные свойства
    public CountryEntity? Country { get; set; }
    public ICollection<TaxDeclarationEntity> TaxDeclarations { get; set; } = new List<TaxDeclarationEntity>();
    public ICollection<TaxCalculationEntity> TaxCalculations { get; set; } = new List<TaxCalculationEntity>();
    public ICollection<LanguagePreferenceEntity> LanguagePreferences { get; set; } = new List<LanguagePreferenceEntity>();
}

