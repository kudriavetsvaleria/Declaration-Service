namespace DeclarationService.Domain.Entities;

/// <summary>
/// Пользователь системы
/// </summary>
public class User
{
    public Guid UserId { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
    public string? GoogleId { get; set; }
    public string CountryCode { get; set; } = string.Empty;
    public DateTime? DateOfBirth { get; set; }
    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;
    public UserRole Role { get; set; } = UserRole.User;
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
    public Country? Country { get; set; }
    public ICollection<TaxDeclaration> TaxDeclarations { get; set; } = new List<TaxDeclaration>();
    public ICollection<TaxCalculation> TaxCalculations { get; set; } = new List<TaxCalculation>();
    public ICollection<LanguagePreference> LanguagePreferences { get; set; } = new List<LanguagePreference>();
}

