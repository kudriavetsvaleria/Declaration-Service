using DeclarationService.Application.Abstractions;
using DeclarationService.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace DeclarationService.Application.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;

    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan EmailVerificationTokenLifetime = TimeSpan.FromHours(24);
    private static readonly TimeSpan PasswordResetTokenLifetime = TimeSpan.FromHours(1);

    public AuthService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IEmailService emailService,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _emailService = emailService;
        _configuration = configuration;
    }

    public async Task<AuthTokens> RegisterAsync(string username, string password, string firstName, string lastName, CancellationToken ct)
    {
        // Normalize username: lowercase, trim
        username = username.Trim().ToLowerInvariant();

        var existingUser = await _userRepository.GetByUsernameAsync(username, ct);
        if (existingUser is not null)
            throw new InvalidOperationException("Користувач з таким нікнеймом вже існує");

        var user = new User
        {
            Username = username,
            Email = null,
            PasswordHash = HashPassword(password),
            FirstName = firstName,
            LastName = lastName,
            CountryCode = "PL",
            RegistrationDate = DateTime.UtcNow,
            IsActive = true,
            EmailConfirmed = false
        };

        await _userRepository.AddAsync(user, ct);
        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthTokens?> LoginAsync(string username, string password, CancellationToken ct)
    {
        username = username.Trim().ToLowerInvariant();
        var user = await _userRepository.GetByUsernameAsync(username, ct);
        if (user is null || !user.IsActive || user.PasswordHash is null)
            return null;
        if (!VerifyPassword(password, user.PasswordHash))
            return null;

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, ct);
        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthTokens> GoogleAuthAsync(string idToken, CancellationToken ct)
    {
        // Verify Google access token via userinfo endpoint
        using var http = new System.Net.Http.HttpClient();
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", idToken);
        var response = await http.GetAsync("https://www.googleapis.com/oauth2/v3/userinfo", ct);

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Недійсний Google токен");

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var root = doc.RootElement;

        var googleId = root.GetProperty("sub").GetString()
            ?? throw new InvalidOperationException("Відсутній Google ID");
        var email = root.TryGetProperty("email", out var emailProp) ? emailProp.GetString() : null;
        var firstName = root.TryGetProperty("given_name", out var fnProp) ? fnProp.GetString() ?? "" : "";
        var lastName = root.TryGetProperty("family_name", out var lnProp) ? lnProp.GetString() ?? "" : "";
        var emailVerified = root.TryGetProperty("email_verified", out var evProp)
            && evProp.ValueKind == System.Text.Json.JsonValueKind.True;

        // Find existing user by GoogleId
        var user = await _userRepository.GetByGoogleIdAsync(googleId, ct);

        if (user is null && email is not null)
        {
            // Try to find by email (user might have registered before Google existed)
            user = await _userRepository.GetByEmailAsync(email, ct);
            if (user is not null)
            {
                // Link Google account
                user.GoogleId = googleId;
                if (emailVerified) user.EmailConfirmed = true;
                await _userRepository.UpdateAsync(user, ct);
            }
        }

        if (user is null)
        {
            // Create new user from Google
            var username = await GenerateUniqueUsernameAsync(email, firstName, lastName, ct);

            user = new User
            {
                Username = username,
                Email = email,
                GoogleId = googleId,
                PasswordHash = null,
                FirstName = firstName,
                LastName = lastName,
                CountryCode = "PL",
                RegistrationDate = DateTime.UtcNow,
                IsActive = true,
                EmailConfirmed = emailVerified
            };

            await _userRepository.AddAsync(user, ct);
        }
        else
        {
            user.LastLoginAtUtc = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user, ct);
        }

        return await IssueTokensAsync(user, ct);
    }

    private async Task<string> GenerateUniqueUsernameAsync(string? email, string firstName, string lastName, CancellationToken ct)
    {
        // Try email prefix first, then name-based
        var candidates = new List<string>();

        if (!string.IsNullOrEmpty(email))
        {
            var prefix = email.Split('@')[0].ToLowerInvariant()
                .Replace(".", "_").Replace("-", "_");
            candidates.Add(prefix);
        }

        if (!string.IsNullOrEmpty(firstName))
            candidates.Add((firstName + lastName).ToLowerInvariant().Replace(" ", "_"));

        candidates.Add("user");

        foreach (var candidate in candidates)
        {
            var clean = System.Text.RegularExpressions.Regex.Replace(candidate, @"[^a-z0-9_]", "");
            if (clean.Length < 3) continue;

            if (await _userRepository.GetByUsernameAsync(clean, ct) is null)
                return clean;

            // Try with random suffix
            var withSuffix = $"{clean}_{Random.Shared.Next(100, 9999)}";
            if (await _userRepository.GetByUsernameAsync(withSuffix, ct) is null)
                return withSuffix;
        }

        return $"user_{Guid.NewGuid():N}"[..16];
    }

    public async Task<AuthTokens?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var (isValid, userId) = await _refreshTokenRepository.ValidateAsync(refreshToken, ct);
        if (!isValid)
            return null;

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return null;

        // Rotate: revoke old token before issuing new pair
        await _refreshTokenRepository.RevokeAsync(refreshToken, ct);
        return await IssueTokensAsync(user, ct);
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct)
    {
        await _refreshTokenRepository.RevokeAsync(refreshToken, ct);
    }

    public async Task<bool> ValidateTokenAsync(string token, CancellationToken ct)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(GetJwtSecret());
            tokenHandler.ValidateToken(token, BuildValidationParameters(key), out _);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<User?> GetUserFromTokenAsync(string token, CancellationToken ct)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(GetJwtSecret());
            var principal = tokenHandler.ValidateToken(token, BuildValidationParameters(key), out _);

            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
                return null;

            return await _userRepository.GetByIdAsync(userId, ct);
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> ConfirmEmailAsync(string email, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null)
            return false;

        user.EmailConfirmed = true;
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    public async Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null || user.PasswordHash is null || !VerifyPassword(oldPassword, user.PasswordHash))
            return false;

        user.PasswordHash = HashPassword(newPassword);
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    public async Task SendVerificationEmailAsync(Guid userId, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null || user.EmailConfirmed)
            return;

        user.EmailVerificationToken = GenerateSecureToken();
        user.EmailVerificationExpires = DateTime.UtcNow.Add(EmailVerificationTokenLifetime);
        await _userRepository.UpdateAsync(user, ct);

        if (user.Email is null) return; // can't send without email

        await _emailService.SendVerificationEmailAsync(
            user.Email, $"{user.FirstName} {user.LastName}",
            user.EmailVerificationToken, ct);
    }

    public async Task<bool> VerifyEmailByTokenAsync(string token, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailVerificationTokenAsync(token, ct);
        if (user is null)
            return false;

        if (user.EmailVerificationExpires is null || user.EmailVerificationExpires < DateTime.UtcNow)
            return false;

        user.EmailConfirmed = true;
        user.EmailVerificationToken = null;
        user.EmailVerificationExpires = null;
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    public async Task<bool> ForgotPasswordAsync(string email, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null)
            return true; // silently succeed to prevent email enumeration

        user.PasswordResetToken = GenerateSecureToken();
        user.PasswordResetExpires = DateTime.UtcNow.Add(PasswordResetTokenLifetime);
        await _userRepository.UpdateAsync(user, ct);

        if (user.Email is not null)
        {
            try
            {
                await _emailService.SendPasswordResetEmailAsync(
                    user.Email, $"{user.FirstName} {user.LastName}",
                    user.PasswordResetToken, ct);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to send password reset email to {email}: {ex.Message}");
            }
        }

        return true;
    }

    public async Task<bool> ResetPasswordAsync(string token, string newPassword, CancellationToken ct)
    {
        var user = await _userRepository.GetByPasswordResetTokenAsync(token, ct);
        if (user is null)
            return false;

        if (user.PasswordResetExpires is null || user.PasswordResetExpires < DateTime.UtcNow)
            return false;

        user.PasswordHash = HashPassword(newPassword);
        user.PasswordResetToken = null;
        user.PasswordResetExpires = null;
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    private async Task<AuthTokens> IssueTokensAsync(User user, CancellationToken ct)
    {
        var accessToken = GenerateJwtToken(user);
        var refreshToken = await _refreshTokenRepository.CreateAsync(
            user.UserId,
            DateTime.UtcNow.Add(RefreshTokenLifetime),
            ct);
        return new AuthTokens(accessToken, refreshToken);
    }

    private string GenerateJwtToken(User user)
    {
        var key = Encoding.UTF8.GetBytes(GetJwtSecret());
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Email, user.Email ?? ""),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"),
                new Claim("username", user.Username),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            }),
            Expires = DateTime.UtcNow.Add(AccessTokenLifetime),
            Issuer = _configuration["Jwt:Issuer"] ?? "DeclarationService",
            Audience = _configuration["Jwt:Audience"] ?? "DeclarationService",
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        return tokenHandler.WriteToken(tokenHandler.CreateToken(tokenDescriptor));
    }

    private TokenValidationParameters BuildValidationParameters(byte[] key) => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = _configuration["Jwt:Issuer"] ?? "DeclarationService",
        ValidateAudience = true,
        ValidAudience = _configuration["Jwt:Audience"] ?? "DeclarationService",
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };

    private string GetJwtSecret() =>
        _configuration["Jwt:Secret"]
        ?? throw new InvalidOperationException("JWT secret is not configured.");

    private static string GenerateSecureToken()
    {
        var bytes = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string HashPassword(string password)
    {
        byte[] salt = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
            rng.GetBytes(salt);

        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(pbkdf2.GetBytes(32))}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        try
        {
            var parts = storedHash.Split(':');
            if (parts.Length != 2)
                return VerifyPasswordLegacy(password, storedHash);

            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] storedHashBytes = Convert.FromBase64String(parts[1]);
            using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
            return CryptographicOperations.FixedTimeEquals(pbkdf2.GetBytes(32), storedHashBytes);
        }
        catch { return false; }
    }

    private static bool VerifyPasswordLegacy(string password, string hash)
    {
        try
        {
            using var sha256 = SHA256.Create();
            return Convert.ToBase64String(sha256.ComputeHash(Encoding.UTF8.GetBytes(password))) == hash;
        }
        catch { return false; }
    }
}
