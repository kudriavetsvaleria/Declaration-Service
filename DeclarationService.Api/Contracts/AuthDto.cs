using System.ComponentModel.DataAnnotations;

namespace DeclarationService.Api.Contracts;

public class RegisterRequest
{
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(200)]
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Password { get; set; } = string.Empty;
}

public class GoogleAuthRequest
{
    [Required]
    [MaxLength(2048)]
    public string AccessToken { get; set; } = string.Empty;
}

public class AuthResponse
{
    public string Token { get; set; } = string.Empty;
    // RefreshToken is no longer returned in the response body.
    // It is stored in an HttpOnly cookie set by the server.
    public UserDto User { get; set; } = null!;
}

public class RefreshRequest
{
    [MaxLength(256)]
    public string RefreshToken { get; set; } = string.Empty;
}

public class ConfirmEmailRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required]
    [MaxLength(200)]
    public string OldPassword { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(200)]
    public string NewPassword { get; set; } = string.Empty;
}

public class ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    [Required]
    [MinLength(8)]
    [MaxLength(200)]
    public string NewPassword { get; set; } = string.Empty;
}

public class UpdateProfileRequest
{
    [MaxLength(100)]
    public string FirstName    { get; set; } = string.Empty;

    [MaxLength(100)]
    public string LastName     { get; set; } = string.Empty;

    [MaxLength(2)]
    [MinLength(2)]
    public string? CountryCode { get; set; }

    [MaxLength(10)]
    public string? DateOfBirth { get; set; } // ISO 8601: "yyyy-MM-dd"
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
    public string? DateOfBirth    { get; set; }
    public string? LastLoginAtUtc { get; set; }
    // Admin list fields
    public bool IsActive          { get; set; } = true;
    public DateTime CreatedAtUtc  { get; set; }
}
