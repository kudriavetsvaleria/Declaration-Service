using DeclarationService.Application.Declarations;
using DeclarationService.Application.Services;
using DeclarationService.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Contracts = DeclarationService.Api.Contracts;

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
        _logger  = logger;
    }

    /// <summary>
    /// Builds the access context for the current request.
    /// Uses ASP.NET Core's built-in IsInRole for role checking — no manual claim parsing.
    /// </summary>
    private DeclarationAccessContext BuildAccessContext()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("Missing identity claim.");

        if (!Guid.TryParse(userIdStr, out var userId))
            throw new UnauthorizedAccessException("Invalid identity claim.");

        return new DeclarationAccessContext(userId, User.IsInRole(UserRoles.Admin));
    }

    [HttpPost]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationDto>> Create(
        [FromBody] Contracts.CreateDeclarationRequest request,
        CancellationToken ct)
    {
        var access = BuildAccessContext();
        var appRequest = new CreateDeclarationRequest(
            request.TaxYear, request.CountryCode, request.Name,
            request.ProfileSnapshot, request.WizardStepId, request.VisitedSteps);

        try
        {
            var result = await _service.CreateAsync(access.UserId, appRequest, ct);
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
            _logger.LogError(ex, "Unexpected error creating declaration for user {UserId}", access.UserId);
            return StatusCode(500, new { error = "Failed to create declaration. Please try again." });
        }
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationDto>> Get(Guid id, CancellationToken ct)
    {
        var item = await _service.GetByIdAsync(id, BuildAccessContext(), ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DeclarationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<DeclarationDto>>> List(CancellationToken ct)
    {
        var items = await _service.ListAsync(BuildAccessContext(), ct);
        return Ok(items);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationDto>> Update(
        Guid id,
        [FromBody] Contracts.UpdateDeclarationRequest request,
        CancellationToken ct)
    {
        var appRequest = new UpdateDeclarationRequest(
            request.TaxYear, request.CountryCode, request.Name,
            request.ProfileSnapshot, request.WizardStepId, request.VisitedSteps);

        try
        {
            var result = await _service.UpdateAsync(id, BuildAccessContext(), appRequest, ct);
            return Ok(result);
        }
        catch (ArgumentException ex)           { return BadRequest(new { error = ex.Message }); }
        catch (InvalidOperationException ex)   { return BadRequest(new { error = ex.Message }); }
        catch (UnauthorizedAccessException)    { return Forbid(); }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            await _service.DeleteAsync(id, BuildAccessContext(), ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)   { return BadRequest(new { error = ex.Message }); }
        catch (UnauthorizedAccessException)    { return Forbid(); }
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType(typeof(DeclarationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DeclarationDto>> Submit(Guid id, CancellationToken ct)
    {
        try
        {
            var result = await _service.SubmitAsync(id, BuildAccessContext(), ct);
            return Ok(result);
        }
        catch (InvalidOperationException ex)  { return BadRequest(new { error = ex.Message }); }
        catch (UnauthorizedAccessException)   { return Forbid(); }
    }
}
