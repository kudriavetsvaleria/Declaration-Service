using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<CountryEntity> Countries => Set<CountryEntity>();
    public DbSet<DeclarationEntity> Declarations => Set<DeclarationEntity>();
    public DbSet<TaxDeclarationEntity> TaxDeclarations => Set<TaxDeclarationEntity>();
    public DbSet<TaxCalculationEntity> TaxCalculations => Set<TaxCalculationEntity>();
    public DbSet<LanguagePreferenceEntity> LanguagePreferences => Set<LanguagePreferenceEntity>();
    public DbSet<TaxRateEntity> TaxRates => Set<TaxRateEntity>();
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // =======================
        // COUNTRIES TABLE
        // =======================
        modelBuilder.Entity<CountryEntity>(e =>
        {
            e.ToTable("Countries");
            e.HasKey(x => x.CountryId);

            e.Property(x => x.CountryName)
                .HasMaxLength(200)
                .IsRequired()
                .HasComment("Название страны");

            e.Property(x => x.CountryCode)
                .HasMaxLength(2)
                .IsRequired()
                .HasComment("Код страны (ISO 3166-1 alpha-2)");

            e.Property(x => x.Currency)
                .HasMaxLength(10)
                .IsRequired()
                .HasComment("Валюта (например, PLN, EUR, USD)");

            e.Property(x => x.TaxSystemType)
                .HasMaxLength(100)
                .IsRequired()
                .HasComment("Тип налогообложения");

            e.Property(x => x.IncomeTaxRates)
                .HasPrecision(5, 2)
                .HasComment("Базовая ставка налога");

            // Индексы
            e.HasIndex(x => x.CountryCode)
                .IsUnique()
                .HasDatabaseName("IX_Countries_CountryCode");
        });

        // =======================
        // USERS TABLE
        // =======================
        modelBuilder.Entity<UserEntity>(e =>
        {
            e.ToTable("Users");
            e.HasKey(x => x.UserId);

            e.Property(x => x.Username)
                .HasMaxLength(50)
                .IsRequired()
                .HasComment("Уникальный никнейм пользователя");

            e.Property(x => x.FirstName)
                .HasMaxLength(100)
                .IsRequired()
                .HasComment("Имя пользователя");

            e.Property(x => x.LastName)
                .HasMaxLength(100)
                .IsRequired()
                .HasComment("Фамилия пользователя");

            e.Property(x => x.Email)
                .HasMaxLength(255)
                .HasComment("Email адрес (опциональный, уникальный)");

            e.Property(x => x.PasswordHash)
                .HasMaxLength(500)
                .HasComment("Хеш пароля (PBKDF2), null для Google-пользователей");

            e.Property(x => x.GoogleId)
                .HasMaxLength(128)
                .HasComment("Google sub (ID токен), null для обычных пользователей");

            e.Property(x => x.CountryCode)
                .HasMaxLength(2)
                .IsRequired()
                .HasComment("Код страны проживания");

            e.Property(x => x.DateOfBirth)
                .HasComment("Дата рождения");

            e.Property(x => x.RegistrationDate)
                .IsRequired()
                .HasDefaultValueSql("NOW()")
                .HasComment("Дата регистрации");

            e.Property(x => x.Role)
                .HasMaxLength(20)
                .IsRequired()
                .HasDefaultValue("User")
                .HasComment("Роль пользователя (User/Admin)");

            e.Property(x => x.LastLoginAtUtc)
                .HasComment("Дата последнего входа");

            e.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true)
                .HasComment("Активен ли аккаунт");

            e.Property(x => x.EmailConfirmed)
                .IsRequired()
                .HasDefaultValue(false)
                .HasComment("Подтвержден ли email");

            e.Property(x => x.EmailVerificationToken)
                .HasMaxLength(64)
                .HasComment("Токен подтверждения email (hex)");

            e.Property(x => x.EmailVerificationExpires)
                .HasComment("Дата истечения токена подтверждения email");

            e.Property(x => x.PasswordResetToken)
                .HasMaxLength(64)
                .HasComment("Токен сброса пароля (hex)");

            e.Property(x => x.PasswordResetExpires)
                .HasComment("Дата истечения токена сброса пароля");

            // Индексы для поиска по токенам
            e.HasIndex(x => x.EmailVerificationToken)
                .HasDatabaseName("IX_Users_EmailVerificationToken");

            e.HasIndex(x => x.PasswordResetToken)
                .HasDatabaseName("IX_Users_PasswordResetToken");

            // Связь с Country через CountryCode
            e.HasOne(x => x.Country)
                .WithMany(c => c.Users)
                .HasForeignKey(x => x.CountryCode)
                .HasPrincipalKey(c => c.CountryCode)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Users_Countries");

            // Индексы
            e.HasIndex(x => x.Username)
                .IsUnique()
                .HasDatabaseName("IX_Users_Username");

            e.HasIndex(x => x.Email)
                .IsUnique()
                .HasFilter("\"Email\" IS NOT NULL")
                .HasDatabaseName("IX_Users_Email");

            e.HasIndex(x => x.GoogleId)
                .IsUnique()
                .HasFilter("\"GoogleId\" IS NOT NULL")
                .HasDatabaseName("IX_Users_GoogleId");

            e.HasIndex(x => x.CountryCode)
                .HasDatabaseName("IX_Users_CountryCode");

            e.HasIndex(x => x.Role)
                .HasDatabaseName("IX_Users_Role");

            e.HasIndex(x => x.IsActive)
                .HasDatabaseName("IX_Users_IsActive");
        });

        // =======================
        // TAX DECLARATIONS TABLE
        // =======================
        modelBuilder.Entity<TaxDeclarationEntity>(e =>
        {
            e.ToTable("TaxDeclarations");
            e.HasKey(x => x.DeclarationId);

            e.Property(x => x.UserId)
                .IsRequired()
                .HasComment("ID пользователя-владельца декларации");

            e.Property(x => x.CountryId)
                .IsRequired()
                .HasComment("ID страны, для которой подана декларация");

            e.Property(x => x.Income)
                .HasPrecision(18, 2)
                .IsRequired()
                .HasComment("Годовой доход");

            e.Property(x => x.TaxAmount)
                .HasPrecision(18, 2)
                .IsRequired()
                .HasComment("Сумма налога");

            e.Property(x => x.EffectiveRate)
                .HasPrecision(5, 2)
                .IsRequired()
                .HasComment("Эффективная ставка налога");

            e.Property(x => x.SubmissionDate)
                .IsRequired()
                .HasDefaultValueSql("NOW()")
                .HasComment("Дата подачи декларации");

            e.Property(x => x.Status)
                .HasMaxLength(50)
                .IsRequired()
                .HasDefaultValue("Не подана")
                .HasComment("Статус декларации (Подана/Не подана)");

            // Связи
            e.HasOne(x => x.User)
                .WithMany(u => u.TaxDeclarations)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict) // Изменено с Cascade на Restrict для избежания циклических зависимостей
                .HasConstraintName("FK_TaxDeclarations_Users");

            e.HasOne(x => x.Country)
                .WithMany(c => c.TaxDeclarations)
                .HasForeignKey(x => x.CountryId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_TaxDeclarations_Countries");

            // Индексы
            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_TaxDeclarations_UserId");

            e.HasIndex(x => x.CountryId)
                .HasDatabaseName("IX_TaxDeclarations_CountryId");

            e.HasIndex(x => x.Status)
                .HasDatabaseName("IX_TaxDeclarations_Status");

            e.HasIndex(x => x.SubmissionDate)
                .HasDatabaseName("IX_TaxDeclarations_SubmissionDate");
        });

        // =======================
        // TAX CALCULATIONS TABLE
        // =======================
        modelBuilder.Entity<TaxCalculationEntity>(e =>
        {
            e.ToTable("TaxCalculations");
            e.HasKey(x => x.CalculationId);

            e.Property(x => x.UserId)
                .IsRequired()
                .HasComment("ID пользователя");

            e.Property(x => x.CountryId)
                .IsRequired()
                .HasComment("ID страны");

            e.Property(x => x.DeclarationId)
                .HasComment("ID декларации (опционально)");

            e.Property(x => x.Income)
                .HasPrecision(18, 2)
                .IsRequired()
                .HasComment("Доход");

            e.Property(x => x.TaxAmount)
                .HasPrecision(18, 2)
                .IsRequired()
                .HasComment("Сумма налога");

            e.Property(x => x.EffectiveRate)
                .HasPrecision(5, 2)
                .IsRequired()
                .HasComment("Ставка налога");

            e.Property(x => x.CalculationDate)
                .IsRequired()
                .HasDefaultValueSql("NOW()")
                .HasComment("Дата расчёта");

            e.Property(x => x.TaxYear)
                .IsRequired()
                .HasComment("Налоговый год");

            e.Property(x => x.CalculationSnapshot)
                .HasColumnType("jsonb")
                .HasComment("Full JSON snapshot of the backend tax calculation result");

            // Связи
            e.HasOne(x => x.User)
                .WithMany(u => u.TaxCalculations)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict) // Изменено с Cascade на Restrict для избежания циклических зависимостей
                .HasConstraintName("FK_TaxCalculations_Users");

            e.HasOne(x => x.Country)
                .WithMany(c => c.TaxCalculations)
                .HasForeignKey(x => x.CountryId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_TaxCalculations_Countries");

            e.HasOne(x => x.TaxDeclaration)
                .WithMany(d => d.TaxCalculations)
                .HasForeignKey(x => x.DeclarationId)
                .OnDelete(DeleteBehavior.Restrict) // Изменено с SetNull на Restrict для избежания циклических зависимостей
                .HasConstraintName("FK_TaxCalculations_TaxDeclarations");

            // Индексы
            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_TaxCalculations_UserId");

            e.HasIndex(x => x.CountryId)
                .HasDatabaseName("IX_TaxCalculations_CountryId");

            e.HasIndex(x => x.DeclarationId)
                .HasDatabaseName("IX_TaxCalculations_DeclarationId");

            e.HasIndex(x => x.TaxYear)
                .HasDatabaseName("IX_TaxCalculations_TaxYear");

            e.HasIndex(x => x.CalculationDate)
                .HasDatabaseName("IX_TaxCalculations_CalculationDate");
        });

        // =======================
        // LANGUAGE PREFERENCES TABLE
        // =======================
        modelBuilder.Entity<LanguagePreferenceEntity>(e =>
        {
            e.ToTable("LanguagePreferences");
            e.HasKey(x => x.LanguageId);

            e.Property(x => x.UserId)
                .IsRequired()
                .HasComment("ID пользователя");

            e.Property(x => x.LanguageCode)
                .HasMaxLength(10)
                .IsRequired()
                .HasComment("Код языка (например, en, uk, pl)");

            e.Property(x => x.IsDefault)
                .IsRequired()
                .HasDefaultValue(false)
                .HasComment("Язык по умолчанию");

            // Связь
            e.HasOne(x => x.User)
                .WithMany(u => u.LanguagePreferences)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict) // Изменено с Cascade на Restrict
                .HasConstraintName("FK_LanguagePreferences_Users");

            // Индексы
            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_LanguagePreferences_UserId");

            e.HasIndex(x => new { x.UserId, x.IsDefault })
                .HasDatabaseName("IX_LanguagePreferences_UserId_IsDefault");
        });

        // =======================
        // TAX RATES TABLE
        // =======================
        modelBuilder.Entity<TaxRateEntity>(e =>
        {
            e.ToTable("TaxRates");
            e.HasKey(x => x.TaxRateId);

            e.Property(x => x.CountryId)
                .IsRequired()
                .HasComment("ID страны");

            e.Property(x => x.Rate)
                .HasPrecision(5, 2)
                .IsRequired()
                .HasComment("Ставка налога");

            e.Property(x => x.TaxYear)
                .IsRequired()
                .HasComment("Год налоговой ставки");

            e.Property(x => x.TaxBracket)
                .HasMaxLength(200)
                .IsRequired()
                .HasComment("Налоговый диапазон (например, до 30,000 EUR, выше 30,000 EUR)");

            // Связь
            e.HasOne(x => x.Country)
                .WithMany(c => c.TaxRates)
                .HasForeignKey(x => x.CountryId)
                .OnDelete(DeleteBehavior.Restrict) // Изменено с Cascade на Restrict для избежания проблем
                .HasConstraintName("FK_TaxRates_Countries");

            // Индексы
            e.HasIndex(x => x.CountryId)
                .HasDatabaseName("IX_TaxRates_CountryId");

            e.HasIndex(x => new { x.CountryId, x.TaxYear })
                .HasDatabaseName("IX_TaxRates_CountryId_TaxYear");
        });

        // =======================
        // REFRESH TOKENS TABLE
        // =======================
        modelBuilder.Entity<RefreshTokenEntity>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(x => x.Id);

            e.Property(x => x.Token)
                .HasMaxLength(64)
                .IsRequired();

            e.Property(x => x.ExpiresAtUtc).IsRequired();
            e.Property(x => x.CreatedAtUtc).IsRequired();
            e.Property(x => x.RevokedAtUtc);

            e.Ignore(x => x.IsRevoked);
            e.Ignore(x => x.IsExpired);
            e.Ignore(x => x.IsActive);

            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_RefreshTokens_Users");

            e.HasIndex(x => x.Token)
                .IsUnique()
                .HasDatabaseName("IX_RefreshTokens_Token");

            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_RefreshTokens_UserId");
        });

        // =======================
        // DECLARATIONS TABLE (legacy)
        // =======================
        modelBuilder.Entity<DeclarationEntity>(e =>
        {
            e.ToTable("Declarations");
            e.HasKey(x => x.Id);

            e.Property(x => x.UserId)
                .IsRequired();

            e.Property(x => x.TaxYear)
                .IsRequired();

            e.Property(x => x.CountryCode)
                .HasMaxLength(2)
                .IsRequired();

            e.Property(x => x.Status)
                .HasMaxLength(32)
                .IsRequired()
                .HasDefaultValue("Draft");

            e.Property(x => x.CreatedAtUtc)
                .IsRequired()
                .HasDefaultValueSql("NOW()");

            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_Declarations_UserId");

            e.HasIndex(x => new { x.UserId, x.Status })
                .HasDatabaseName("IX_Declarations_UserId_Status");

            e.HasIndex(x => x.TaxYear)
                .HasDatabaseName("IX_Declarations_TaxYear");

            e.HasIndex(x => x.CreatedAtUtc)
                .HasDatabaseName("IX_Declarations_CreatedAtUtc");
        });
    }
}
