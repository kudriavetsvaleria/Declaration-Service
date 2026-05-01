using DeclarationService.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Contracts = DeclarationService.Api.Contracts;
using System.Security.Claims;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = "Admin")]
public class UsersController : ControllerBase
{
    private readonly IUserRepository _userRepository;

    public UsersController(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<Contracts.UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<Contracts.UserDto>>> List(CancellationToken ct)
    {
        var users = await _userRepository.ListAllAsync(ct);
        var userDtos = users.Select(u => new Contracts.UserDto
        {
            Id = u.UserId.ToString(),
            Email = u.Email,
            FirstName = u.FirstName,
            LastName = u.LastName,
            Role = u.Role.ToString(),
            EmailConfirmed = u.EmailConfirmed,
            IsActive = u.IsActive,
            CreatedAtUtc = u.RegistrationDate,
            LastLoginAtUtc = u.LastLoginAtUtc?.ToString("O")
        }).ToList();

        return Ok(userDtos);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(Contracts.UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Contracts.UserDto>> Get(Guid id, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user is null)
        {
            return NotFound();
        }

        return Ok(new Contracts.UserDto
        {
            Id = user.UserId.ToString(),
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role.ToString(),
            EmailConfirmed = user.EmailConfirmed,
            IsActive = user.IsActive,
            CreatedAtUtc = user.RegistrationDate,
            LastLoginAtUtc = user.LastLoginAtUtc?.ToString("O")
        });
    }

    [HttpPut("{id:guid}/role")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> UpdateRole(Guid id, [FromBody] UpdateRoleRequest request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user is null)
        {
            return NotFound();
        }

        if (!Enum.TryParse<DeclarationService.Domain.Entities.UserRole>(request.Role, out var role))
        {
            return BadRequest(new { error = "Невірна роль" });
        }

        user.Role = role;
        await _userRepository.UpdateAsync(user, ct);

        return Ok(new { message = "Роль оновлено" });
    }

    [HttpPut("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest request, CancellationToken ct)
    {
        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user is null)
        {
            return NotFound();
        }

        user.IsActive = request.IsActive;
        await _userRepository.UpdateAsync(user, ct);

        return Ok(new { message = "Статус оновлено" });
    }
}

public class UpdateRoleRequest
{
    public string Role { get; set; } = string.Empty;
}

public class UpdateStatusRequest
{
    public bool IsActive { get; set; }
}

