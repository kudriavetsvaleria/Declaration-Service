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
    private readonly IConfiguration _configuration;

    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public AuthService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _configuration = configuration;
    }

    public async Task<AuthTokens> RegisterAsync(string email, string password, string firstName, string lastName, CancellationToken ct)
    {
        var existingUser = await _userRepository.GetByEmailAsync(email, ct);
        if (existingUser is not null)
            throw new InvalidOperationException("Користувач з таким email вже існує");

        var user = new User
        {
            Email = email,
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

    public async Task<AuthTokens?> LoginAsync(string email, string password, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null || !user.IsActive || !VerifyPassword(password, user.PasswordHash))
            return null;

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, ct);
        return await IssueTokensAsync(user, ct);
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
        if (user is null || !VerifyPassword(oldPassword, user.PasswordHash))
            return false;

        user.PasswordHash = HashPassword(newPassword);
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
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"),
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
