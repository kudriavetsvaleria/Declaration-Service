namespace DeclarationService.Application.Auth;

/// <summary>
/// Returned by every auth operation that produces tokens.
/// Carries both tokens and the caller's user info so the API layer
/// never needs a second round-trip to the database.
/// </summary>
public sealed record AuthResult(
    string AccessToken,
    string RefreshToken,
    UserInfo User
);
