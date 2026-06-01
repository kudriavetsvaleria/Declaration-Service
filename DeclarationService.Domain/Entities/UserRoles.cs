namespace DeclarationService.Domain.Entities;

/// <summary>
/// String constants that mirror the <see cref="UserRole"/> enum values.
/// Use these wherever a role string is compared (claims, EF queries, seeder, policies).
/// </summary>
public static class UserRoles
{
    public const string User  = nameof(UserRole.User);
    public const string Admin = nameof(UserRole.Admin);
}
