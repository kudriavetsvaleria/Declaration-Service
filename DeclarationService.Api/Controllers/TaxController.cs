using DeclarationService.Application.Tax;
using DeclarationService.Domain.Tax;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/tax")]
public class TaxController : ControllerBase
{
    private readonly ITaxCalculationService _calculationService;

    public TaxController(ITaxCalculationService calculationService)
    {
        _calculationService = calculationService;
    }

    /// <summary>
    /// Calculate tax for a given profile. Available to both authenticated and anonymous users.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("calculate")]
    [ProducesResponseType(typeof(TaxCalculationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TaxCalculationResult>> Calculate([FromBody] TaxCalculateRequest request, CancellationToken ct)
    {
        if (request.Profile is null)
            return BadRequest("Profile is required.");

        var countryCode = request.CountryCode?.ToUpperInvariant();
        if (string.IsNullOrEmpty(countryCode))
        {
            // Infer country from residence periods if not explicitly provided
            countryCode = request.Profile.ResidencePeriods
                .FirstOrDefault()?.Country?.ToUpperInvariant() ?? "BG";
        }

        try
        {
            var result = await _calculationService.CalculateAsync(request.Profile, countryCode, ct);
            return Ok(result);
        }
        catch (NotSupportedException ex)
        {
            return UnprocessableEntity(new { error = ex.Message });
        }
    }
}

public class TaxCalculateRequest
{
    public string? CountryCode { get; set; }
    public TaxProfile? Profile { get; set; }
}
