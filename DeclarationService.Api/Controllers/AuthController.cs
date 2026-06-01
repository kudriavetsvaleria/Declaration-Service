using DeclarationService.Application.Abstractions;
using DeclarationService.Application.Auth;
using DeclarationService.Domain.Entities; // UserRoles
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Contracts = DeclarationService.Api.Contracts;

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

    private const string RefreshCookieName = "refreshToken";

    public AuthController(
        IAuthService authService,
        IUserRepository userRepository,
        IHostEnvironment env,
        ILogger<AuthController> logger,
        IConfiguration configuration)
    {
        _authService  = authService;
        _userRepository = userRepository;
        _env          = env;
        _logger       = logger;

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
        if (string.IsNullOrWhiteSpace(request.Username))
            return BadRequest(new { error = "Username is required." });
        if (request.Username.Length is < 3 or > 50)
            return BadRequest(new { error = "Username must be 3–50 characters." });
        if (!System.Text.RegularExpressions.Regex.IsMatch(request.Username, @"^[a-zA-Z0-9_]+$"))
            return BadRequest(new { error = "Username may only contain letters, digits and _." });
        if (string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { error = "Password is required." });
        if (request.Password.Length < 8)
            return BadRequest(new { error = "Password must be at least 8 characters." });
        if (request.Password.Length > 200)
            return BadRequest(new { error = "Password is too long." });

        try
        {
            var result = await _authService.RegisterAsync(
                request.Username, request.Password, string.Empty, string.Empty, ct);

            SetRefreshTokenCookie(result.RefreshToken);
            return Ok(BuildAuthResponse(result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DbUpdateException dbEx)
        {
            _logger.LogError(dbEx, "Database error during registration for username {Username}", request.Username);
            return StatusCode(500, new { error = "Database error during registration." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during registration for username {Username}", request.Username);
            return StatusCode(500, new { error = "Registration failed. Please try again." });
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
        var result = await _authService.LoginAsync(request.Username, request.Password, ct);
        if (result is null)
        {
            _logger.LogWarning("Failed login for username {Username} from {IP}",
                request.Username, HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid username or password." });
        }

        _logger.LogInformation("Successful login for user {UserId}", result.User.UserId);
        SetRefreshTokenCookie(result.RefreshToken);
        return Ok(BuildAuthResponse(result));
    }

    [HttpPost("refresh")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.AuthResponse>> Refresh(CancellationToken ct)
    {
        var refreshToken = Request.Cookies[RefreshCookieName];
        if (string.IsNullOrWhiteSpace(refreshToken))
            return Unauthorized(new { error = "Session expired. Please sign in again." });

        var result = await _authService.RefreshAsync(refreshToken, ct);
        if (result is null)
        {
            ClearRefreshTokenCookie();
            return Unauthorized(new { error = "Session expired. Please sign in again." });
        }

        SetRefreshTokenCookie(result.RefreshToken);
        return Ok(BuildAuthResponse(result));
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
        return Ok(new { message = "Signed out successfully." });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(Contracts.UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.UserDto>> GetCurrentUser(CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null)
            return Unauthorized();

        return Ok(BuildUserDto(user));
    }

    [HttpPut("profile")]
    [Authorize]
    [ProducesResponseType(typeof(Contracts.UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.UserDto>> UpdateProfile(
        [FromBody] Contracts.UpdateProfileRequest request,
        CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null) return Unauthorized();

        var firstName = (request.FirstName ?? string.Empty).Trim();
        var lastName  = (request.LastName  ?? string.Empty).Trim();

        if (firstName.Length > 100)
            return BadRequest(new { error = "First name is too long (max 100 characters)." });
        if (lastName.Length > 100)
            return BadRequest(new { error = "Last name is too long (max 100 characters)." });

        user.FirstName = firstName;
        user.LastName  = lastName;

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
        if (string.IsNullOrWhiteSpace(request.AccessToken))
            return BadRequest(new { error = "Google access token is required." });

        try
        {
            var result = await _authService.GoogleAuthAsync(request.AccessToken, ct);
            SetRefreshTokenCookie(result.RefreshToken);
            return Ok(BuildAuthResponse(result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Google auth error");
            return StatusCode(500, new { error = "Google authentication failed. Please try again." });
        }
    }

    /// <summary>Admin-only: manually confirm a user's email without a token.</summary>
    [HttpPost("confirm-email")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ConfirmEmail(
        [FromBody] Contracts.ConfirmEmailRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return BadRequest(new { error = "Email is required." });

        var result = await _authService.ConfirmEmailAsync(request.Email, ct);
        if (!result)
            return BadRequest(new { error = "Could not confirm email." });

        _logger.LogInformation("Admin {AdminId} manually confirmed email {Email}",
            User.FindFirstValue(ClaimTypes.NameIdentifier), request.Email);

        return Ok(new { message = "Email confirmed." });
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ChangePassword(
        [FromBody] Contracts.ChangePasswordRequest request,
        CancellationToken ct)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return BadRequest(new { error = "New password must be at least 8 characters." });
        if (request.NewPassword.Length > 200)
            return BadRequest(new { error = "New password is too long." });

        var result = await _authService.ChangePasswordAsync(userId, request.OldPassword, request.NewPassword, ct);
        if (!result)
            return BadRequest(new { error = "Incorrect current password." });

        _logger.LogInformation("User {UserId} changed their password", userId);
        return Ok(new { message = "Password changed successfully." });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private bool TryGetCurrentUserId(out Guid userId)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(claim, out userId);
    }

    private void SetRefreshTokenCookie(string token)
    {
        Response.Cookies.Append(RefreshCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure   = !_env.IsDevelopment(),
            SameSite = _cookieSameSite,
            Expires  = DateTimeOffset.UtcNow.AddDays(7),
            Path     = "/api/v1/auth",
        });
    }

    private void ClearRefreshTokenCookie()
    {
        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure   = !_env.IsDevelopment(),
            SameSite = _cookieSameSite,
            Path     = "/api/v1/auth",
        });
    }

    // ── DTO builders ──────────────────────────────────────────────────────────

    private static Contracts.AuthResponse BuildAuthResponse(AuthResult result) => new()
    {
        Token = result.AccessToken,
        User  = BuildUserInfo(result.User)
    };

    private static Contracts.UserDto BuildUserInfo(UserInfo u) => new()
    {
        Id             = u.UserId.ToString(),
        Username       = u.Username,
        Email          = u.Email,
        FirstName      = u.FirstName,
        LastName       = u.LastName,
        Role           = u.Role,
        EmailConfirmed = u.EmailConfirmed,
        HasGoogleAuth  = u.HasGoogleAuth,
        LastLoginAtUtc = u.LastLoginAtUtc?.ToString("O"),
    };

    private static Contracts.UserDto BuildUserDto(Domain.Entities.User user) => new()
    {
        Id             = user.UserId.ToString(),
        Username       = user.Username,
        Email          = user.Email,
        FirstName      = user.FirstName,
        LastName       = user.LastName,
        Role           = user.Role.ToString(),
        EmailConfirmed = user.EmailConfirmed,
        HasGoogleAuth  = user.GoogleId is not null,
        LastLoginAtUtc = user.LastLoginAtUtc?.ToString("O"),
    };
}
