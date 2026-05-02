using DeclarationService.Application.Security;
using Xunit;

namespace DeclarationService.Tests.Security;

public class PasswordHasherTests
{
    // ── Hash format ─────────────────────────────────────────────────────────

    [Fact]
    public void Hash_ProducesBase64SaltColonHash_Format()
    {
        var hash = PasswordHasher.Hash("StrongPassword1!");
        var parts = hash.Split(':');
        Assert.Equal(2, parts.Length);
        // Both parts must be valid Base64
        Assert.True(IsBase64(parts[0]), "salt must be Base64");
        Assert.True(IsBase64(parts[1]), "hash must be Base64");
    }

    [Fact]
    public void Hash_ProducesDifferentOutputForSamePassword_DueToRandomSalt()
    {
        var hash1 = PasswordHasher.Hash("SamePassword123!");
        var hash2 = PasswordHasher.Hash("SamePassword123!");
        Assert.NotEqual(hash1, hash2);
    }

    // ── Correct verification ─────────────────────────────────────────────────

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        const string password = "MySecretPassword99!";
        var hash = PasswordHasher.Hash(password);
        Assert.True(PasswordHasher.Verify(password, hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = PasswordHasher.Hash("CorrectPassword1!");
        Assert.False(PasswordHasher.Verify("WrongPassword1!", hash));
    }

    // ── Brute-force resistance ───────────────────────────────────────────────

    [Theory]
    [InlineData("password")]
    [InlineData("123456")]
    [InlineData("admin")]
    [InlineData("' OR 1=1--")]            // SQLi payload
    [InlineData("<script>alert(1)</script>")] // XSS payload
    public void Verify_MaliciousOrWeakInput_DoesNotCrashAndReturnsFalse(string malicious)
    {
        var hash = PasswordHasher.Hash("LegitimatePassword1!");
        Assert.False(PasswordHasher.Verify(malicious, hash));
    }

    // ── Tampered hash ────────────────────────────────────────────────────────

    [Fact]
    public void Verify_TamperedHash_ReturnsFalse()
    {
        var hash = PasswordHasher.Hash("OriginalPassword1!");
        var tampered = hash[..^4] + "XXXX";
        Assert.False(PasswordHasher.Verify("OriginalPassword1!", tampered));
    }

    [Fact]
    public void Verify_EmptyPassword_ReturnsFalse()
    {
        var hash = PasswordHasher.Hash("RealPassword1!");
        Assert.False(PasswordHasher.Verify("", hash));
    }

    [Fact]
    public void Verify_NullStoredHash_ReturnsFalse()
    {
        Assert.False(PasswordHasher.Verify("AnyPassword1!", ""));
    }

    // ── Hash throws on invalid input ─────────────────────────────────────────

    [Fact]
    public void Hash_EmptyPassword_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => PasswordHasher.Hash(""));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static bool IsBase64(string s)
    {
        try { Convert.FromBase64String(s); return true; }
        catch { return false; }
    }
}
