namespace DeclarationService.Api.Contracts;

public class RegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class GoogleAuthRequest
{
    public string AccessToken { get; set; } = string.Empty;
}

public class AuthResponse
{
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public UserDto User { get; set; } = null!;
}

public class RefreshRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class ConfirmEmailRequest
{
    public string Email { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    public string OldPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    public string NewPassword { get; set; } = string.Empty;
}

public class UpdateProfileRequest
{
    public string FirstName    { get; set; } = string.Empty;
    public string LastName     { get; set; } = string.Empty;
    public string? CountryCode { get; set; }
    public string? DateOfBirth { get; set; } // ISO 8601: "1990-05-20"
}

public class UserDto
{
    public string Id              { get; set; } = string.Empty;
    public string Username        { get; set; } = string.Empty;
    public string? Email          { get; set; }
    public string FirstName       { get; set; } = string.Empty;
    public string LastName        { get; set; } = string.Empty;
    public string Role            { get; set; } = string.Empty;
    public bool EmailConfirmed    { get; set; }
    public bool HasGoogleAuth     { get; set; }
    public string? CountryCode    { get; set; }
    public string? DateOfBirth    { get; set; }        // "yyyy-MM-dd"
    public string? LastLoginAtUtc { get; set; }        // ISO 8601 string
    // Admin list fields
    public bool IsActive          { get; set; } = true;
    public DateTime CreatedAtUtc  { get; set; }
}
