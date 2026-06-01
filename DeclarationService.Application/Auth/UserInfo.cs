namespace DeclarationService.Application.Auth;

/// <summary>
/// Application-layer representation of an authenticated user.
/// Returned alongside tokens after login/register — avoids leaking the Domain entity
/// through the IAuthService interface boundary.
/// </summary>
public sealed record UserInfo(
    Guid UserId,
    string Username,
    string? Email,
    string FirstName,
    string LastName,
    string Role,
    bool EmailConfirmed,
    bool HasGoogleAuth,
    DateTime? LastLoginAtUtc
);
