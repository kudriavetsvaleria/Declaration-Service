using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;

namespace DeclarationService.Infrastructure.Persistence.Mapping;

/// <summary>
/// Single source of truth for User ↔ UserEntity mapping.
/// Any new field is added here once — all repositories stay in sync automatically.
/// </summary>
internal static class UserMappingExtensions
{
    internal static UserEntity ToEntity(this User user) => new()
    {
        UserId           = user.UserId,
        Username         = user.Username,
        Email            = user.Email,
        FirstName        = user.FirstName,
        LastName         = user.LastName,
        PasswordHash     = user.PasswordHash,
        GoogleId         = user.GoogleId,
        RegistrationDate = user.RegistrationDate,
        Role             = user.Role.ToString(),
        LastLoginAtUtc   = user.LastLoginAtUtc,
        IsActive         = user.IsActive,
        EmailConfirmed   = user.EmailConfirmed
    };

    internal static void UpdateFrom(this UserEntity entity, User user)
    {
        entity.Username         = user.Username;
        entity.Email            = user.Email;
        entity.FirstName        = user.FirstName;
        entity.LastName         = user.LastName;
        entity.PasswordHash     = user.PasswordHash;
        entity.GoogleId         = user.GoogleId;
        entity.RegistrationDate = user.RegistrationDate;
        entity.Role             = user.Role.ToString();
        entity.LastLoginAtUtc   = user.LastLoginAtUtc;
        entity.IsActive         = user.IsActive;
        entity.EmailConfirmed   = user.EmailConfirmed;
    }

    internal static User ToDomain(this UserEntity e) => new()
    {
        UserId           = e.UserId,
        Username         = e.Username,
        Email            = e.Email,
        FirstName        = e.FirstName,
        LastName         = e.LastName,
        PasswordHash     = e.PasswordHash,
        GoogleId         = e.GoogleId,
        RegistrationDate = e.RegistrationDate,
        Role             = Enum.TryParse<UserRole>(e.Role, out var role) ? role : UserRole.User,
        LastLoginAtUtc   = e.LastLoginAtUtc,
        IsActive         = e.IsActive,
        EmailConfirmed   = e.EmailConfirmed
    };
}
