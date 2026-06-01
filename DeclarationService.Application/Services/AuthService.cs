using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DeclarationService.Application.Abstractions;
using DeclarationService.Application.Auth;
using DeclarationService.Application.Options;
using DeclarationService.Application.Security;
using DeclarationService.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace DeclarationService.Application.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IEmailVerificationTokenRepository _emailVerificationTokenRepository;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly IEmailService _emailService;
    private readonly JwtOptions _jwt;
    private readonly IHttpClientFactory _httpClientFactory;

    private static readonly TimeSpan AccessTokenLifetime              = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime             = TimeSpan.FromDays(7);
    private static readonly TimeSpan EmailVerificationTokenLifetime   = TimeSpan.FromHours(24);
    private static readonly TimeSpan PasswordResetTokenLifetime       = TimeSpan.FromHours(1);

    public AuthService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IEmailVerificationTokenRepository emailVerificationTokenRepository,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        IEmailService emailService,
        IOptions<JwtOptions> jwtOptions,
        IHttpClientFactory httpClientFactory)
    {
        _userRepository                   = userRepository;
        _refreshTokenRepository           = refreshTokenRepository;
        _emailVerificationTokenRepository = emailVerificationTokenRepository;
        _passwordResetTokenRepository     = passwordResetTokenRepository;
        _emailService                     = emailService;
        _jwt                              = jwtOptions.Value;
        _httpClientFactory                = httpClientFactory;
    }

    // ── Auth operations ───────────────────────────────────────────────────────

    public async Task<AuthResult> RegisterAsync(
        string username, string password, string firstName, string lastName, CancellationToken ct)
    {
        username = username.Trim().ToLowerInvariant();

        var existing = await _userRepository.GetByUsernameAsync(username, ct);
        if (existing is not null)
            throw new InvalidOperationException("A user with this username already exists.");

        var user = new User
        {
            Username         = username,
            Email            = null,
            PasswordHash     = PasswordHasher.Hash(password),
            FirstName        = firstName,
            LastName         = lastName,
            RegistrationDate = DateTime.UtcNow,
            IsActive         = true,
            EmailConfirmed   = false
        };

        await _userRepository.AddAsync(user, ct);
        return await IssueResultAsync(user, ct);
    }

    public async Task<AuthResult?> LoginAsync(string username, string password, CancellationToken ct)
    {
        username = username.Trim().ToLowerInvariant();

        var user = await _userRepository.GetByUsernameAsync(username, ct);
        if (user is null || !user.IsActive || user.PasswordHash is null)
            return null;

        if (!PasswordHasher.Verify(password, user.PasswordHash))
            return null;

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, ct);

        return await IssueResultAsync(user, ct);
    }

    public async Task<AuthResult> GoogleAuthAsync(string accessToken, CancellationToken ct)
    {
        using var http = _httpClientFactory.CreateClient("GoogleUserInfo");
        http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await http.GetAsync("https://www.googleapis.com/oauth2/v3/userinfo", ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Invalid Google token.");

        using var doc = System.Text.Json.JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;

        var googleId      = root.GetProperty("sub").GetString()
                            ?? throw new InvalidOperationException("Missing Google ID.");
        var email         = root.TryGetProperty("email",          out var ep)  ? ep.GetString()  : null;
        var firstName     = root.TryGetProperty("given_name",     out var fnp) ? fnp.GetString() ?? "" : "";
        var lastName      = root.TryGetProperty("family_name",    out var lnp) ? lnp.GetString() ?? "" : "";
        var emailVerified = root.TryGetProperty("email_verified", out var evp)
                           && evp.ValueKind == System.Text.Json.JsonValueKind.True;

        var user = await _userRepository.GetByGoogleIdAsync(googleId, ct);

        if (user is null && email is not null)
        {
            user = await _userRepository.GetByEmailAsync(email, ct);
            if (user is not null)
            {
                user.GoogleId = googleId;
                if (emailVerified) user.EmailConfirmed = true;
                await _userRepository.UpdateAsync(user, ct);
            }
        }

        if (user is null)
        {
            var username = await GenerateUniqueUsernameAsync(email, firstName, lastName, ct);
            user = new User
            {
                Username         = username,
                Email            = email,
                GoogleId         = googleId,
                PasswordHash     = null,
                FirstName        = firstName,
                LastName         = lastName,
                RegistrationDate = DateTime.UtcNow,
                IsActive         = true,
                EmailConfirmed   = emailVerified
            };
            await _userRepository.AddAsync(user, ct);
        }
        else
        {
            user.LastLoginAtUtc = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user, ct);
        }

        return await IssueResultAsync(user, ct);
    }

    public async Task<AuthResult?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var (isValid, userId) = await _refreshTokenRepository.ValidateAsync(refreshToken, ct);
        if (!isValid)
            return null;

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null || !user.IsActive)
            return null;

        // Rotate: revoke old, issue new pair.
        await _refreshTokenRepository.RevokeAsync(refreshToken, ct);
        return await IssueResultAsync(user, ct);
    }

    public Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken ct) =>
        _refreshTokenRepository.RevokeAsync(refreshToken, ct);

    // ── Profile mutations ─────────────────────────────────────────────────────

    public async Task<bool> ChangePasswordAsync(
        Guid userId, string oldPassword, string newPassword, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null || user.PasswordHash is null)
            return false;

        if (!PasswordHasher.Verify(oldPassword, user.PasswordHash))
            return false;

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    // ── Email verification ────────────────────────────────────────────────────

    public async Task SendVerificationEmailAsync(Guid userId, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null || user.EmailConfirmed || user.Email is null)
            return;

        await _emailVerificationTokenRepository.DeleteByUserIdAsync(userId, ct);

        var token = new Domain.Entities.EmailVerificationToken
        {
            UserId       = userId,
            Token        = GenerateSecureToken(),
            ExpiresAtUtc = DateTime.UtcNow.Add(EmailVerificationTokenLifetime)
        };
        await _emailVerificationTokenRepository.AddAsync(token, ct);

        await _emailService.SendVerificationEmailAsync(
            user.Email, $"{user.FirstName} {user.LastName}", token.Token, ct);
    }

    public async Task<bool> VerifyEmailByTokenAsync(string token, CancellationToken ct)
    {
        var record = await _emailVerificationTokenRepository.GetByTokenAsync(token, ct);
        if (record is null || record.ExpiresAtUtc < DateTime.UtcNow)
            return false;

        var user = await _userRepository.GetByIdAsync(record.UserId, ct);
        if (user is null)
            return false;

        user.EmailConfirmed = true;
        await _userRepository.UpdateAsync(user, ct);
        await _emailVerificationTokenRepository.DeleteByUserIdAsync(record.UserId, ct);
        return true;
    }

    // ── Password reset ────────────────────────────────────────────────────────

    public async Task<bool> ForgotPasswordAsync(string email, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null)
            return true; // Silently succeed to prevent email enumeration.

        await _passwordResetTokenRepository.DeleteByUserIdAsync(user.UserId, ct);

        var token = new Domain.Entities.PasswordResetToken
        {
            UserId       = user.UserId,
            Token        = GenerateSecureToken(),
            ExpiresAtUtc = DateTime.UtcNow.Add(PasswordResetTokenLifetime)
        };
        await _passwordResetTokenRepository.AddAsync(token, ct);

        if (user.Email is not null)
        {
            try
            {
                await _emailService.SendPasswordResetEmailAsync(
                    user.Email, $"{user.FirstName} {user.LastName}", token.Token, ct);
            }
            catch
            {
                // Email delivery failure must not reveal whether the account exists.
            }
        }

        return true;
    }

    public async Task<bool> ResetPasswordAsync(string token, string newPassword, CancellationToken ct)
    {
        var record = await _passwordResetTokenRepository.GetByTokenAsync(token, ct);
        if (record is null || record.ExpiresAtUtc < DateTime.UtcNow)
            return false;

        var user = await _userRepository.GetByIdAsync(record.UserId, ct);
        if (user is null)
            return false;

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        await _userRepository.UpdateAsync(user, ct);
        await _passwordResetTokenRepository.DeleteByUserIdAsync(record.UserId, ct);
        return true;
    }

    // ── Admin operations ──────────────────────────────────────────────────────

    public async Task<bool> ConfirmEmailAsync(string email, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null)
            return false;

        user.EmailConfirmed = true;
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    /// <summary>
    /// Issues a new access+refresh token pair and assembles an AuthResult.
    /// Single place — no second DB call needed after login/register.
    /// </summary>
    private async Task<AuthResult> IssueResultAsync(User user, CancellationToken ct)
    {
        var accessToken  = GenerateJwtToken(user);
        var refreshToken = await _refreshTokenRepository.CreateAsync(
            user.UserId, DateTime.UtcNow.Add(RefreshTokenLifetime), ct);

        return new AuthResult(accessToken, refreshToken, ToUserInfo(user));
    }

    private string GenerateJwtToken(User user)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Email,          user.Email ?? string.Empty),
                new Claim(ClaimTypes.Name,           $"{user.FirstName} {user.LastName}"),
                new Claim("username",                user.Username),
                new Claim(ClaimTypes.Role,           user.Role.ToString())
            }),
            Expires            = DateTime.UtcNow.Add(AccessTokenLifetime),
            Issuer             = _jwt.Issuer,
            Audience           = _jwt.Audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Secret)),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(descriptor));
    }

    /// <summary>
    /// Generates a unique username without N+1 DB queries.
    /// Uses a GUID suffix as final fallback — guaranteed unique, no extra DB read.
    /// </summary>
    private async Task<string> GenerateUniqueUsernameAsync(
        string? email, string firstName, string lastName, CancellationToken ct)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrEmpty(email))
        {
            var prefix = System.Text.RegularExpressions.Regex.Replace(
                email.Split('@')[0].ToLowerInvariant().Replace(".", "_").Replace("-", "_"),
                @"[^a-z0-9_]", "");
            if (prefix.Length >= 3)
                candidates.Add(prefix);
        }

        if (!string.IsNullOrEmpty(firstName))
        {
            var nameBased = System.Text.RegularExpressions.Regex.Replace(
                (firstName + lastName).ToLowerInvariant().Replace(" ", "_"),
                @"[^a-z0-9_]", "");
            if (nameBased.Length >= 3)
                candidates.Add(nameBased);
        }

        foreach (var candidate in candidates)
        {
            if (await _userRepository.GetByUsernameAsync(candidate, ct) is null)
                return candidate;
        }

        // Guid suffix guarantees uniqueness — no additional DB read needed.
        var baseName = candidates.Count > 0
            ? candidates[0][..Math.Min(candidates[0].Length, 12)]
            : "user";
        return $"{baseName}_{Guid.NewGuid():N}"[..Math.Min(32, baseName.Length + 33)];
    }

    private static UserInfo ToUserInfo(User user) => new(
        UserId        : user.UserId,
        Username      : user.Username,
        Email         : user.Email,
        FirstName     : user.FirstName,
        LastName      : user.LastName,
        Role          : user.Role.ToString(),
        EmailConfirmed: user.EmailConfirmed,
        HasGoogleAuth : user.GoogleId is not null,
        LastLoginAtUtc: user.LastLoginAtUtc
    );

    private static string GenerateSecureToken()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
