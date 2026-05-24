using DeclarationService.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/users/me/language")]
[Authorize]
public class LanguageController : ControllerBase
{
    private readonly ILanguagePreferenceService _service;

    public LanguageController(ILanguagePreferenceService service)
    {
        _service = service;
    }

    private Guid GetUserId()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (claim is null || !Guid.TryParse(claim.Value, out var userId))
            throw new UnauthorizedAccessException("Невірний токен");
        return userId;
    }

    [HttpGet]
    [ProducesResponseType(typeof(LanguageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LanguageDto>> Get(CancellationToken ct)
    {
        var code = await _service.GetDefaultLanguageAsync(GetUserId(), ct);
        if (code is null)
            return NoContent();

        return Ok(new LanguageDto(code));
    }

    [HttpPut]
    [ProducesResponseType(typeof(LanguageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LanguageDto>> Set(
        [FromBody] SetLanguageRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.LanguageCode))
            return BadRequest(new { error = "languageCode is required" });

        try
        {
            await _service.SetDefaultLanguageAsync(GetUserId(), request.LanguageCode, ct);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }

        return Ok(new LanguageDto(request.LanguageCode.ToLowerInvariant()));
    }
}

public record LanguageDto(string LanguageCode);
public record SetLanguageRequest(string LanguageCode);
