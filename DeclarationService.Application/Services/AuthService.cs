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
    private readonly IConfiguration _configuration;

    public AuthService(IUserRepository userRepository, IConfiguration configuration)
    {
        _userRepository = userRepository;
        _configuration = configuration;
    }

    public async Task<string> RegisterAsync(string email, string password, string firstName, string lastName, CancellationToken ct)
    {
        // Перевірка, чи користувач вже існує
        var existingUser = await _userRepository.GetByEmailAsync(email, ct);
        if (existingUser is not null)
        {
            throw new InvalidOperationException("Користувач з таким email вже існує");
        }

        // Хешування пароля
        var passwordHash = HashPassword(password);

        var user = new User
        {
            Email = email,
            PasswordHash = passwordHash,
            FirstName = firstName,
            LastName = lastName,
            CountryCode = "PL", // Значение по умолчанию, можно будет изменить в настройках
            RegistrationDate = DateTime.UtcNow,
            IsActive = true,
            EmailConfirmed = false
        };

        await _userRepository.AddAsync(user, ct);

        return GenerateJwtToken(user);
    }

    public async Task<string?> LoginAsync(string email, string password, CancellationToken ct)
    {
        var user = await _userRepository.GetByEmailAsync(email, ct);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        // Перевірка пароля
        if (!VerifyPassword(password, user.PasswordHash))
        {
            return null;
        }

        // Оновлення часу останнього входу
        user.LastLoginAtUtc = DateTime.UtcNow;
        await _userRepository.UpdateAsync(user, ct);

        return GenerateJwtToken(user);
    }

    public async Task<bool> ValidateTokenAsync(string token, CancellationToken ct)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Secret"] ?? "your-secret-key-min-32-characters-long-for-security");
            
            tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = _configuration["Jwt:Issuer"] ?? "DeclarationService",
                ValidateAudience = true,
                ValidAudience = _configuration["Jwt:Audience"] ?? "DeclarationService",
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            }, out SecurityToken validatedToken);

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
            var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Secret"] ?? "your-secret-key-min-32-characters-long-for-security");
            
            var principal = tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = _configuration["Jwt:Issuer"] ?? "DeclarationService",
                ValidateAudience = true,
                ValidAudience = _configuration["Jwt:Audience"] ?? "DeclarationService",
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            }, out SecurityToken validatedToken);

            var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
            {
                return null;
            }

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
        {
            return false;
        }

        user.EmailConfirmed = true;
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    public async Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null)
        {
            return false;
        }

        if (!VerifyPassword(oldPassword, user.PasswordHash))
        {
            return false;
        }

        user.PasswordHash = HashPassword(newPassword);
        await _userRepository.UpdateAsync(user, ct);
        return true;
    }

    private string GenerateJwtToken(User user)
    {
        var key = Encoding.UTF8.GetBytes(_configuration["Jwt:Secret"] ?? "your-secret-key-min-32-characters-long-for-security");
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Name, $"{user.FirstName} {user.LastName}"),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            }),
            Expires = DateTime.UtcNow.AddDays(7),
            Issuer = _configuration["Jwt:Issuer"] ?? "DeclarationService",
            Audience = _configuration["Jwt:Audience"] ?? "DeclarationService",
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    /// <summary>
    /// Хешує пароль використовуючи PBKDF2 з 100,000 ітерацій (безпечний стандарт)
    /// </summary>
    private static string HashPassword(string password)
    {
        // Генерація випадкової солі (16 байт = 128 біт)
        byte[] salt = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(salt);
        }

        // PBKDF2 з 100,000 ітерацій (рекомендовано OWASP)
        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
        byte[] hash = pbkdf2.GetBytes(32); // 32 байти = 256 біт

        // Формат: salt:hash (base64)
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// Перевіряє пароль проти збереженого хешу
    /// </summary>
    private static bool VerifyPassword(string password, string storedHash)
    {
        try
        {
            // Розділити salt і hash
            var parts = storedHash.Split(':');
            if (parts.Length != 2)
            {
                // Старий формат (SHA256) - для міграції
                return VerifyPasswordLegacy(password, storedHash);
            }

            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] storedHashBytes = Convert.FromBase64String(parts[1]);

            // Обчислити хеш для введеного пароля
            using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, 100000, HashAlgorithmName.SHA256);
            byte[] computedHash = pbkdf2.GetBytes(32);

            // Порівняти хеші (захист від timing attacks)
            return CryptographicOperations.FixedTimeEquals(computedHash, storedHashBytes);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Перевірка для старих паролів (SHA256) - для міграції
    /// </summary>
    private static bool VerifyPasswordLegacy(string password, string hash)
    {
        try
        {
            using var sha256 = SHA256.Create();
            var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            var passwordHash = Convert.ToBase64String(hashedBytes);
            return passwordHash == hash;
        }
        catch
        {
            return false;
        }
    }
}

