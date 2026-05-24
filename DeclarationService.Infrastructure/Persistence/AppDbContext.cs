using DeclarationService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<DeclarationEntity> Declarations => Set<DeclarationEntity>();
    public DbSet<LanguagePreferenceEntity> LanguagePreferences => Set<LanguagePreferenceEntity>();
    public DbSet<RefreshTokenEntity> RefreshTokens => Set<RefreshTokenEntity>();
    public DbSet<EmailVerificationTokenEntity> EmailVerificationTokens => Set<EmailVerificationTokenEntity>();
    public DbSet<PasswordResetTokenEntity> PasswordResetTokens => Set<PasswordResetTokenEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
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

            e.HasIndex(x => x.Role)
                .HasDatabaseName("IX_Users_Role");

            e.HasIndex(x => x.IsActive)
                .HasDatabaseName("IX_Users_IsActive");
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
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_LanguagePreferences_Users");

            // Индексы
            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_LanguagePreferences_UserId");

            e.HasIndex(x => new { x.UserId, x.IsDefault })
                .HasDatabaseName("IX_LanguagePreferences_UserId_IsDefault");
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

            e.Property(x => x.Name)
                .HasMaxLength(255)
                .HasComment("User-facing draft name");

            e.Property(x => x.ProfileSnapshot)
                .HasColumnType("jsonb")
                .HasComment("Full TaxProfile JSON snapshot for wizard drafts");

            e.Property(x => x.WizardStepId)
                .HasMaxLength(100)
                .HasComment("The wizard step the user was on when last saved");

            e.Property(x => x.VisitedSteps)
                .HasColumnType("jsonb")
                .HasComment("JSON array of visited wizard step IDs");
        });

        // =======================
        // EMAIL VERIFICATION TOKENS TABLE
        // =======================
        modelBuilder.Entity<EmailVerificationTokenEntity>(e =>
        {
            e.ToTable("EmailVerificationTokens");
            e.HasKey(x => x.Id);

            e.Property(x => x.Token)
                .HasMaxLength(64)
                .IsRequired();

            e.Property(x => x.ExpiresAtUtc).IsRequired();

            e.Property(x => x.CreatedAtUtc)
                .IsRequired()
                .HasDefaultValueSql("NOW()");

            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EmailVerificationTokens_Users");

            e.HasIndex(x => x.Token)
                .IsUnique()
                .HasDatabaseName("IX_EmailVerificationTokens_Token");

            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_EmailVerificationTokens_UserId");
        });

        // =======================
        // PASSWORD RESET TOKENS TABLE
        // =======================
        modelBuilder.Entity<PasswordResetTokenEntity>(e =>
        {
            e.ToTable("PasswordResetTokens");
            e.HasKey(x => x.Id);

            e.Property(x => x.Token)
                .HasMaxLength(64)
                .IsRequired();

            e.Property(x => x.ExpiresAtUtc).IsRequired();

            e.Property(x => x.CreatedAtUtc)
                .IsRequired()
                .HasDefaultValueSql("NOW()");

            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_PasswordResetTokens_Users");

            e.HasIndex(x => x.Token)
                .IsUnique()
                .HasDatabaseName("IX_PasswordResetTokens_Token");

            e.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_PasswordResetTokens_UserId");
        });
    }
}
