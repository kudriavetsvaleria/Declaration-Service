using System.Security.Claims;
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
    private readonly JwtOptions _jwt;
    private readonly IHttpClientFactory _httpClientFactory;

    private static readonly TimeSpan AccessTokenLifetime  = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public AuthService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IOptions<JwtOptions> jwtOptions,
        IHttpClientFactory httpClientFactory)
    {
        _userRepository         = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwt                    = jwtOptions.Value;
        _httpClientFactory      = httpClientFactory;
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
            EmailConfirmed   = true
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

}
