using DeclarationService.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    public AuthController(IAuthService authService, IUserRepository userRepository)
    {
        _authService = authService;
        _userRepository = userRepository;
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(Contracts.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<Contracts.AuthResponse>> Register(
        [FromBody] Contracts.RegisterRequest request,
        CancellationToken ct)
    {
        try
        {
            // Валидация входных данных
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new { error = "Email обов'язковий" });
            }

            if (string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { error = "Пароль обов'язковий" });
            }

            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            {
                return BadRequest(new { error = "Ім'я та прізвище обов'язкові" });
            }

            var token = await _authService.RegisterAsync(
                request.Email,
                request.Password,
                request.FirstName,
                request.LastName,
                ct);

            var user = await _authService.GetUserFromTokenAsync(token, ct);
            if (user is null)
            {
                return BadRequest(new { error = "Не вдалося створити користувача" });
            }

            return Ok(new Contracts.AuthResponse
            {
                Token = token,
                User = new Contracts.UserDto
                {
                    Id = user.UserId.ToString(),
                    Email = user.Email,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Role = user.Role.ToString(),
                    EmailConfirmed = user.EmailConfirmed
                }
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DbUpdateException dbEx)
        {
            // Ошибка базы данных
            Console.WriteLine($"Database error during registration: {dbEx}");
            var innerMessage = dbEx.InnerException?.Message ?? dbEx.Message;
            
            if (innerMessage.Contains("FOREIGN KEY") || innerMessage.Contains("CountryCode"))
            {
                return BadRequest(new { error = "Невірний код країни. Переконайтеся, що таблиця Countries заповнена." });
            }
            
            return StatusCode(500, new { error = "Помилка бази даних при реєстрації. Перевірте налаштування БД." });
        }
        catch (Exception ex)
        {
            // Логируем ошибку для отладки
            Console.WriteLine($"Registration error: {ex}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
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
        var token = await _authService.LoginAsync(request.Email, request.Password, ct);
        if (token is null)
        {
            return Unauthorized(new { error = "Невірний email або пароль" });
        }

        var user = await _authService.GetUserFromTokenAsync(token, ct);
        if (user is null)
        {
            return Unauthorized(new { error = "Не вдалося отримати дані користувача" });
        }

        return Ok(new Contracts.AuthResponse
        {
            Token = token,
            User = new Contracts.UserDto
            {
                Id = user.UserId.ToString(),
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Role = user.Role.ToString(),
                EmailConfirmed = user.EmailConfirmed
            }
        });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(Contracts.UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<Contracts.UserDto>> GetCurrentUser(CancellationToken ct)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return Unauthorized();
        }

        var user = await _userRepository.GetByIdAsync(userId, ct);
        if (user is null)
        {
            return Unauthorized();
        }

        return Ok(new Contracts.UserDto
        {
            Id = user.UserId.ToString(),
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role.ToString(),
            EmailConfirmed = user.EmailConfirmed
        });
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
        {
            return BadRequest(new { error = "Не вдалося підтвердити email" });
        }

        return Ok(new { message = "Email підтверджено" });
    }

    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ChangePassword(
        [FromBody] Contracts.ChangePasswordRequest request,
        CancellationToken ct)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
        {
            return Unauthorized();
        }

        var result = await _authService.ChangePasswordAsync(userId, request.OldPassword, request.NewPassword, ct);
        if (!result)
        {
            return BadRequest(new { error = "Невірний старий пароль" });
        }

        return Ok(new { message = "Пароль змінено" });
    }
}

