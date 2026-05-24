using DeclarationService.Application.Declarations;
using DeclarationService.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Contracts = DeclarationService.Api.Contracts;
using Microsoft.AspNetCore.RateLimiting;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/declarations")]
[Authorize]
public class DeclarationsController : ControllerBase
{
    private readonly IDeclarationService _service;
    private readonly ILogger<DeclarationsController> _logger;

    public DeclarationsController(IDeclarationService service, ILogger<DeclarationsController> logger)
    {
        _service = service;
        _logger = logger;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
        {
            throw new UnauthorizedAccessException("Невірний токен");
        }
        return userId;
    }

    private bool IsAdmin()
    {
        var roleClaim = User.FindFirst(ClaimTypes.Role);
        return roleClaim?.Value == "Admin";
    }

    [HttpPost]
    [ProducesResponseType(typeof(DeclarationService.Application.Declarations.DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationService.Application.Declarations.DeclarationDto>> Create(
        [FromBody] Contracts.CreateDeclarationRequest request,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var appRequest = new CreateDeclarationRequest(
            request.TaxYear,
            request.CountryCode,
            request.Name,
            request.ProfileSnapshot,
            request.WizardStepId,
            request.VisitedSteps
        );
        try
        {
            var result = await _service.CreateAsync(userId, appRequest, ct);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating declaration for user {UserId}", userId);
            return StatusCode(500, new { error = "Помилка при створенні декларації. Будь ласка, спробуйте ще раз." });
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DeclarationService.Application.Declarations.DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationService.Application.Declarations.DeclarationDto>> Get(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();
        var item = await _service.GetByIdAsync(id, userId, isAdmin, ct);
        if (item is null) return NotFound();
        return Ok(item);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DeclarationService.Application.Declarations.DeclarationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<DeclarationService.Application.Declarations.DeclarationDto>>> List(CancellationToken ct)
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();
        var items = await _service.ListAsync(userId, isAdmin, ct);
        return Ok(items);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(DeclarationService.Application.Declarations.DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationService.Application.Declarations.DeclarationDto>> Update(
        Guid id,
        [FromBody] Contracts.UpdateDeclarationRequest request,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();
        try
        {
            var appRequest = new UpdateDeclarationRequest(
                request.TaxYear,
                request.CountryCode,
                request.Name,
                request.ProfileSnapshot,
                request.WizardStepId,
                request.VisitedSteps
            );
            var result = await _service.UpdateAsync(id, userId, isAdmin, appRequest, ct);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { error = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();
        try
        {
            await _service.DeleteAsync(id, userId, isAdmin, ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(typeof(DeclarationService.Application.Declarations.DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationService.Application.Declarations.DeclarationDto>> Submit(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var isAdmin = IsAdmin();
        try
        {
            var result = await _service.SubmitAsync(id, userId, isAdmin, ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { error = ex.Message });
        }
    }
}
