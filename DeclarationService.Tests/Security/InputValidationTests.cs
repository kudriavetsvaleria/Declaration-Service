using System.ComponentModel.DataAnnotations;
using DeclarationService.Api.Contracts;
using Xunit;

namespace DeclarationService.Tests.Security;

/// <summary>
/// Verifies that request contracts enforce maximum and minimum length constraints
/// so that oversized inputs are rejected before reaching the application layer.
/// </summary>
public class InputValidationTests
{
    // ── RegisterRequest ──────────────────────────────────────────────────────

    [Fact]
    public void RegisterRequest_UsernameExceeds50Chars_FailsValidation()
    {
        var model = new RegisterRequest { Username = new string('a', 51), Password = "StrongPass1!" };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void RegisterRequest_PasswordExceeds200Chars_FailsValidation()
    {
        var model = new RegisterRequest { Username = "validuser", Password = new string('a', 201) };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void RegisterRequest_PasswordTooShort_FailsValidation()
    {
        var model = new RegisterRequest { Username = "validuser", Password = "short" };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void RegisterRequest_ValidData_PassesValidation()
    {
        var model = new RegisterRequest { Username = "valid_user", Password = "StrongPassword1!" };
        Assert.True(IsValid(model));
    }

    // ── UpdateProfileRequest ─────────────────────────────────────────────────

    [Fact]
    public void UpdateProfileRequest_FirstNameExceeds100Chars_FailsValidation()
    {
        var model = new UpdateProfileRequest { FirstName = new string('A', 101) };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void UpdateProfileRequest_CountryCodeThreeChars_FailsValidation()
    {
        var model = new UpdateProfileRequest { CountryCode = "POL" };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void UpdateProfileRequest_CountryCodeOneChar_FailsValidation()
    {
        var model = new UpdateProfileRequest { CountryCode = "P" };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void UpdateProfileRequest_ValidTwoLetterCode_PassesValidation()
    {
        var model = new UpdateProfileRequest { CountryCode = "PL" };
        Assert.True(IsValid(model));
    }

    // ── ForgotPasswordRequest ────────────────────────────────────────────────

    [Fact]
    public void ForgotPasswordRequest_InvalidEmail_FailsValidation()
    {
        var model = new ForgotPasswordRequest { Email = "not-an-email" };
        Assert.False(IsValid(model));
    }

    [Fact]
    public void ForgotPasswordRequest_EmailTooLong_FailsValidation()
    {
        var model = new ForgotPasswordRequest { Email = new string('a', 250) + "@x.com" };
        Assert.False(IsValid(model));
    }

    // ── CreateDeclarationRequest ─────────────────────────────────────────────

    [Fact]
    public void CreateDeclarationRequest_TaxYearBelow2000_FailsValidation()
    {
        var model = new CreateDeclarationRequest(1999, "PL");
        Assert.False(IsValid(model));
    }

    [Fact]
    public void CreateDeclarationRequest_TaxYearAbove2100_FailsValidation()
    {
        var model = new CreateDeclarationRequest(2101, "PL");
        Assert.False(IsValid(model));
    }

    [Fact]
    public void CreateDeclarationRequest_ValidYearAndCode_PassesValidation()
    {
        var model = new CreateDeclarationRequest(2024, "PL");
        Assert.True(IsValid(model));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static bool IsValid(object model)
    {
        var ctx = new ValidationContext(model, null, null);
        var results = new List<ValidationResult>();
        return Validator.TryValidateObject(model, ctx, results, validateAllProperties: true);
    }
}
