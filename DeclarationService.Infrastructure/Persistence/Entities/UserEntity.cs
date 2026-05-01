namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность пользователя в базе данных
/// </summary>
public class UserEntity
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = default!;
    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public string? GoogleId { get; set; }
    public string CountryCode { get; set; } = default!;
    public DateTime? DateOfBirth { get; set; }
    public DateTime RegistrationDate { get; set; }
    public string Role { get; set; } = "User";
    public DateTime? LastLoginAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public bool EmailConfirmed { get; set; } = false;

    // Email verification
    public string? EmailVerificationToken { get; set; }
    public DateTime? EmailVerificationExpires { get; set; }

    // Password reset
    public string? PasswordResetToken { get; set; }
    public DateTime? PasswordResetExpires { get; set; }

    // Навигационные свойства
    public CountryEntity? Country { get; set; }
    public ICollection<TaxDeclarationEntity> TaxDeclarations { get; set; } = new List<TaxDeclarationEntity>();
    public ICollection<TaxCalculationEntity> TaxCalculations { get; set; } = new List<TaxCalculationEntity>();
    public ICollection<LanguagePreferenceEntity> LanguagePreferences { get; set; } = new List<LanguagePreferenceEntity>();
}

