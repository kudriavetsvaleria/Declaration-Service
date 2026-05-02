using DeclarationService.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Contracts = DeclarationService.Api.Contracts;
using Microsoft.Extensions.Hosting;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IUserRepository _userRepository;
    private readonly IHostEnvironment _env;
    private readonly ILogger<AuthController> _logger;
    private readonly SameSiteMode _cookieSameSite;

    // Cookie name for the HttpOnly refresh token.
    private const string RefreshCookieName = "refreshToken";

    public AuthController(
        IAuthService authService,
        IUserRepository userRepository,
        IHostEnvironment env,
        ILogger<AuthController> logger,
        IConfiguration configuration)
    {
        _authService = authService;
        _userRepository = userRepository;
        _env = env;
        _logger = logger;

        // Read Cookie:SameSite from config (default: Lax).
        //
        // • Lax  — safe default: cookie is NOT sent on cross-site POST/XHR,
        //          but IS sent on top-level cross-site GET navigation.
        //          Works for both single-domain and cross-subdomain setups
        //          (e.g. app.example.com → api.example.com).
        //
        // • Strict — even stricter: cookie not sent even on top-level navigation
        //            from an external site. Use when frontend and backend share
        //            exactly the same origin (e.g. localhost dev).
        //
        // POST /refresh and POST /logout always require the cookie, and since
        // SameSite=Lax blocks cross-site POST requests, both values are safe
        // against CSRF on those endpoints.
        var raw = configuration["Cookie:SameSite"] ?? "Lax";
        _cookieSameSite = Enum.TryParse<SameSiteMode>(raw, ignoreCase: true, out var parsed)
            ? parsed
            : SameSiteMode.Lax;
    }

    [HttpPost("register")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Contracts.AuthResponse>> Register(
        [FromBody] Contracts.RegisterRequest request,
        CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Username))
                return BadRequest(new { error = "Нікнейм обов'язковий" });
            if (request.Username.Length < 3 || request.Username.Length > 50)
                return BadRequest(new { error = "Нікнейм повинен містити від 3 до 50 символів" });
            if (!System.Text.RegularExpressions.Regex.IsMatch(request.Username, @"^[a-zA-Z0-9_]+$"))
                return BadRequest(new { error = "Нікнейм може містити лише латинські літери, цифри та _" });
            if (string.IsNullOrWhiteSpace(request.Password))
                return BadRequest(new { error = "Пароль обов'язковий" });
            if (request.Password.Length < 8)
                return BadRequest(new { error = "Пароль повинен містити щонайменше 8 символів" });
            if (request.Password.Length > 200)
                return BadRequest(new { error = "Пароль занадто довгий" });

            var tokens = await _authService.RegisterAsync(
                request.Username, request.Password, string.Empty, string.Empty, ct);

            var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
            if (user is null)
                return BadRequest(new { error = "Не вдалося створити користувача" });

            SetRefreshTokenCookie(tokens.RefreshToken);
            return Ok(BuildAuthResponse(tokens.AccessToken, user));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DbUpdateException dbEx)
        {
            _logger.LogError(dbEx, "Database error during registration for username {Username}", request.Username);
            var inner = dbEx.InnerException?.Message ?? dbEx.Message;
            if (inner.Contains("FOREIGN KEY") || inner.Contains("CountryCode"))
                return BadRequest(new { error = "Невірний код країни." });
            return StatusCode(500, new { error = "Помилка бази даних при реєстрації." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during registration for username {Username}", request.Username);
            return StatusCode(500, new { error = "Помилка реєстрації. Будь ласка, спробуйте ще раз." });
        }
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.AuthResponse>> Login(
        [FromBody] Contracts.LoginRequest request,
        CancellationToken ct)
    {
        var tokens = await _authService.LoginAsync(request.Username, request.Password, ct);
        if (tokens is null)
        {
            _logger.LogWarning("Failed login attempt for username {Username} from {IP}",
                request.Username, HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Невірний нікнейм або пароль" });
        }

        var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
        if (user is null)
            return Unauthorized(new { error = "Не вдалося отримати дані користувача" });

        _logger.LogInformation("Successful login for user {UserId}", user.UserId);
        SetRefreshTokenCookie(tokens.RefreshToken);
        return Ok(BuildAuthResponse(tokens.AccessToken, user));
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.AuthResponse>> Refresh(CancellationToken ct)
    {
        // Refresh token comes exclusively from the HttpOnly cookie — never from the body.
        var refreshToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrWhiteSpace(refreshToken))
            return Unauthorized(new { error = "Сесія закінчилась. Увійдіть знову." });

        var tokens = await _authService.RefreshAsync(refreshToken, ct);
        if (tokens is null)
        {
            ClearRefreshTokenCookie();
            return Unauthorized(new { error = "Сесія закінчилась. Увійдіть знову." });
        }

        var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
        if (user is null)
        {
            ClearRefreshTokenCookie();
            return Unauthorized(new { error = "Не вдалося отримати дані користувача" });
        }

        SetRefreshTokenCookie(tokens.RefreshToken);
        return Ok(BuildAuthResponse(tokens.AccessToken, user));
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> Logout(CancellationToken ct)
    {
        var refreshToken = Request.Cookies[RefreshCookieName];
        if (!string.IsNullOrWhiteSpace(refreshToken))
            await _authService.RevokeRefreshTokenAsync(refreshToken, ct);

        ClearRefreshTokenCookie();
        return Ok(new { message = "Вихід виконано" });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(Contracts.UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.UserDto>> GetCurrentUser(CancellationToken ct)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
            return Unauthorized();

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null)
            return Unauthorized();

        return Ok(BuildUserDto(user));
    }

    [Authorize]
    [HttpPut("profile")]
    [ProducesResponseType(typeof(Contracts.UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.UserDto>> UpdateProfile(
        [FromBody] Contracts.UpdateProfileRequest request,
        CancellationToken ct)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
            return Unauthorized();

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null) return Unauthorized();

        var firstName = (request.FirstName ?? string.Empty).Trim();
        var lastName  = (request.LastName  ?? string.Empty).Trim();

        if (firstName.Length > 100)
            return BadRequest(new { error = "Ім'я занадто довге (макс. 100 символів)" });
        if (lastName.Length > 100)
            return BadRequest(new { error = "Прізвище занадто довге (макс. 100 символів)" });

        user.FirstName = firstName;
        user.LastName  = lastName;

        if (request.CountryCode is not null)
        {
            var code = request.CountryCode.Trim().ToUpperInvariant();
            if (!IsValidCountryCode(code))
                return BadRequest(new { error = "Невірний код країни" });
            user.CountryCode = code;
        }

        if (request.DateOfBirth is not null)
        {
            if (!DateTime.TryParseExact(request.DateOfBirth, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var dob))
                return BadRequest(new { error = "Дата народження має бути у форматі yyyy-MM-dd" });

            if (dob > DateTime.UtcNow || dob < new DateTime(1900, 1, 1))
                return BadRequest(new { error = "Невірна дата народження" });

            user.DateOfBirth = DateTime.SpecifyKind(dob, DateTimeKind.Utc);
        }

        await _userRepository.UpdateAsync(user, ct);
        return Ok(BuildUserDto(user));
    }

    [HttpPost("google")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Contracts.AuthResponse>> GoogleAuth(
        [FromBody] Contracts.GoogleAuthRequest request,
        CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.AccessToken))
                return BadRequest(new { error = "Google access token обов'язковий" });

            var tokens = await _authService.GoogleAuthAsync(request.AccessToken, ct);
            var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
            if (user is null)
                return BadRequest(new { error = "Не вдалося отримати дані користувача" });

            SetRefreshTokenCookie(tokens.RefreshToken);
            return Ok(BuildAuthResponse(tokens.AccessToken, user));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Google auth error");
            return StatusCode(500, new { error = "Помилка Google авторизації. Будь ласка, спробуйте ще раз." });
        }
    }

    /// <summary>
    /// Admin-only: manually confirm a user's email without a token.
    /// Normal email confirmation uses GET /verify-email/{token}.
    /// </summary>
    [HttpPost("confirm-email")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ConfirmEmail(
        [FromBody] Contracts.ConfirmEmailRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return BadRequest(new { error = "Email обов'язковий" });

        var result = await _authService.ConfirmEmailAsync(request.Email, ct);
        if (!result)
            return BadRequest(new { error = "Не вдалося підтвердити email" });

        _logger.LogInformation("Admin {AdminId} manually confirmed email {Email}",
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value, request.Email);
        return Ok(new { message = "Email підтверджено" });
    }

    [HttpGet("verify-email/{token}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> VerifyEmail([FromRoute] string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
            return BadRequest(new { error = "Недійсний токен" });

        var result = await _authService.VerifyEmailByTokenAsync(token, ct);
        if (!result)
            return BadRequest(new { error = "Недійсний або прострочений токен підтвердження" });

        return Ok(new { message = "Email успішно підтверджено" });
    }

    [HttpPost("resend-verification")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> ResendVerification(CancellationToken ct)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
            return Unauthorized();

        await _authService.SendVerificationEmailAsync(userId, ct);
        return Ok(new { message = "Лист верифікації надіслано" });
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> ForgotPassword(
        [FromBody] Contracts.ForgotPasswordRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 255)
            return Ok(new { message = "Якщо акаунт існує, лист з інструкціями надіслано" });

        await _authService.ForgotPasswordAsync(request.Email, ct);
        return Ok(new { message = "Якщо акаунт існує, лист з інструкціями надіслано" });
    }

    [HttpPost("reset-password/{token}")]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ResetPassword(
        [FromRoute] string token,
        [FromBody] Contracts.ResetPasswordRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128)
            return BadRequest(new { error = "Недійсний токен" });

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return BadRequest(new { error = "Пароль повинен містити щонайменше 8 символів" });
        if (request.NewPassword.Length > 200)
            return BadRequest(new { error = "Пароль занадто довгий" });

        var result = await _authService.ResetPasswordAsync(token, request.NewPassword, ct);
        if (!result)
            return BadRequest(new { error = "Недійсний або прострочений токен відновлення" });

        return Ok(new { message = "Пароль успішно змінено" });
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ChangePassword(
        [FromBody] Contracts.ChangePasswordRequest request,
        CancellationToken ct)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return BadRequest(new { error = "Новий пароль повинен містити щонайменше 8 символів" });
        if (request.NewPassword.Length > 200)
            return BadRequest(new { error = "Новий пароль занадто довгий" });

        var result = await _authService.ChangePasswordAsync(userId, request.OldPassword, request.NewPassword, ct);
        if (!result)
            return BadRequest(new { error = "Невірний старий пароль" });

        _logger.LogInformation("User {UserId} changed their password", userId);
        return Ok(new { message = "Пароль змінено" });
    }

    // ── Cookie helpers ───────────────────────────────────────────────────────

    private void SetRefreshTokenCookie(string token)
    {
        Response.Cookies.Append(RefreshCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            // In development the backend runs on plain HTTP → Secure must be false.
            // In production HTTPS is mandatory → Secure = true.
            Secure   = !_env.IsDevelopment(),
            SameSite = _cookieSameSite,
            Expires  = DateTimeOffset.UtcNow.AddDays(7),
            // Restrict the cookie to auth routes only — it will not be sent
            // to /api/v1/declarations or any other route.
            Path     = "/api/v1/auth",
        });
    }

    private void ClearRefreshTokenCookie()
    {
        // The options on Delete must match the original Set-Cookie exactly
        // (same Path, SameSite, Secure) so the browser removes the right cookie.
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure   = !_env.IsDevelopment(),
            SameSite = _cookieSameSite,
            Path     = "/api/v1/auth",
        });
    }

    // ── Allowlist ────────────────────────────────────────────────────────────

    private static readonly HashSet<string> AllowedCountryCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "BG", "PL", "DE", "ES", "FR", "CZ"
    };

    private static bool IsValidCountryCode(string code) =>
        code.Length == 2 && AllowedCountryCodes.Contains(code);

    // ── DTO builders ─────────────────────────────────────────────────────────

    private static Contracts.UserDto BuildUserDto(DeclarationService.Domain.Entities.User user) => new()
    {
        Id             = user.UserId.ToString(),
        Username       = user.Username,
        Email          = user.Email,
        FirstName      = user.FirstName,
        LastName       = user.LastName,
        Role           = user.Role.ToString(),
        EmailConfirmed = user.EmailConfirmed,
        HasGoogleAuth  = user.GoogleId is not null,
        CountryCode    = string.IsNullOrEmpty(user.CountryCode) ? null : user.CountryCode,
        DateOfBirth    = user.DateOfBirth?.ToString("yyyy-MM-dd"),
        LastLoginAtUtc = user.LastLoginAtUtc?.ToString("O"),
    };

    private static Contracts.AuthResponse BuildAuthResponse(
        string accessToken,
        DeclarationService.Domain.Entities.User user) =>
        new() { Token = accessToken, User = BuildUserDto(user) };
}
