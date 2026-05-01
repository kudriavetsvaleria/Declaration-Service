using DeclarationService.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    public AuthController(IAuthService authService, IUserRepository userRepository, IHostEnvironment env)
    {
        _authService = authService;
        _userRepository = userRepository;
        _env = env;
    }

    [HttpPost("register")]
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
            if (request.Username.Length < 3 || request.Username.Length > 30)
                return BadRequest(new { error = "Нікнейм повинен містити від 3 до 30 символів" });
            if (!System.Text.RegularExpressions.Regex.IsMatch(request.Username, @"^[a-zA-Z0-9_]+$"))
                return BadRequest(new { error = "Нікнейм може містити лише латинські літери, цифри та _" });
            if (string.IsNullOrWhiteSpace(request.Password))
                return BadRequest(new { error = "Пароль обов'язковий" });

            var tokens = await _authService.RegisterAsync(
                request.Username, request.Password, string.Empty, string.Empty, ct);

            var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
            if (user is null)
                return BadRequest(new { error = "Не вдалося створити користувача" });

            return Ok(BuildAuthResponse(tokens, user));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DbUpdateException dbEx)
        {
            Console.WriteLine($"Database error during registration: {dbEx}");
            var inner = dbEx.InnerException?.Message ?? dbEx.Message;
            if (inner.Contains("FOREIGN KEY") || inner.Contains("CountryCode"))
                return BadRequest(new { error = "Невірний код країни." });
            return StatusCode(500, new { error = "Помилка бази даних при реєстрації." });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Registration error: {ex}");
            return StatusCode(500, new { error = $"Помилка реєстрації: {ex.Message}" });
        }
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.AuthResponse>> Login(
        [FromBody] Contracts.LoginRequest request,
        CancellationToken ct)
    {
        var tokens = await _authService.LoginAsync(request.Username, request.Password, ct);
        if (tokens is null)
            return Unauthorized(new { error = "Невірний нікнейм або пароль" });

        var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
        if (user is null)
            return Unauthorized(new { error = "Не вдалося отримати дані користувача" });

        return Ok(BuildAuthResponse(tokens, user));
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.AuthResponse>> Refresh(
        [FromBody] Contracts.RefreshRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Unauthorized(new { error = "Refresh token обов'язковий" });

        var tokens = await _authService.RefreshAsync(request.RefreshToken, ct);
        if (tokens is null)
            return Unauthorized(new { error = "Недійсний або прострочений refresh token" });

        var user = await _authService.GetUserFromTokenAsync(tokens.AccessToken, ct);
        if (user is null)
            return Unauthorized(new { error = "Не вдалося отримати дані користувача" });

        return Ok(BuildAuthResponse(tokens, user));
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> Logout(
        [FromBody] Contracts.RefreshRequest request,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
            await _authService.RevokeRefreshTokenAsync(request.RefreshToken, ct);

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

        user.FirstName = (request.FirstName ?? string.Empty).Trim();
        user.LastName  = (request.LastName  ?? string.Empty).Trim();

        if (request.CountryCode is not null)
            user.CountryCode = request.CountryCode.Trim().ToUpperInvariant();

        if (request.DateOfBirth is not null && DateTime.TryParse(request.DateOfBirth, out var dob))
            user.DateOfBirth = DateTime.SpecifyKind(dob, DateTimeKind.Utc);

        await _userRepository.UpdateAsync(user, ct);
        return Ok(BuildUserDto(user));
    }

    [HttpPost("google")]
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

            return Ok(BuildAuthResponse(tokens, user));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Google auth error: {ex}");
            var msg = _env.IsDevelopment()
                ? $"{ex.GetType().Name}: {ex.Message}"
                : "Помилка Google авторизації";
            return StatusCode(500, new { error = msg });
        }
    }

    [HttpPost("confirm-email")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ConfirmEmail(
        [FromBody] Contracts.ConfirmEmailRequest request,
        CancellationToken ct)
    {
        var result = await _authService.ConfirmEmailAsync(request.Email, ct);
        if (!result)
            return BadRequest(new { error = "Не вдалося підтвердити email" });

        return Ok(new { message = "Email підтверджено" });
    }

    [HttpGet("verify-email/{token}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> VerifyEmail([FromRoute] string token, CancellationToken ct)
    {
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
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> ForgotPassword(
        [FromBody] Contracts.ForgotPasswordRequest request,
        CancellationToken ct)
    {
        await _authService.ForgotPasswordAsync(request.Email, ct);
        return Ok(new { message = "Якщо акаунт існує, лист з інструкціями надіслано" });
    }

    [HttpPost("reset-password/{token}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ResetPassword(
        [FromRoute] string token,
        [FromBody] Contracts.ResetPasswordRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            return BadRequest(new { error = "Пароль повинен містити щонайменше 6 символів" });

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

        var result = await _authService.ChangePasswordAsync(userId, request.OldPassword, request.NewPassword, ct);
        if (!result)
            return BadRequest(new { error = "Невірний старий пароль" });

        return Ok(new { message = "Пароль змінено" });
    }

    // ── Shared helpers ──────────────────────────────────────────────────────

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

    private static Contracts.AuthResponse BuildAuthResponse(AuthTokens tokens, DeclarationService.Domain.Entities.User user) =>
        new() { Token = tokens.AccessToken, RefreshToken = tokens.RefreshToken, User = BuildUserDto(user) };
}
