using DeclarationService.Application.Tax;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DeclarationService.Api.Controllers;

[ApiController]
[Route("api/v1/exchange-rates")]
public class ExchangeRatesController : ControllerBase
{
    private readonly IExchangeRateProvider _rateProvider;

    public ExchangeRatesController(IExchangeRateProvider rateProvider)
    {
        _rateProvider = rateProvider;
    }

    /// <summary>
    /// Returns current exchange rates for the given base currency.
    /// Supported base currencies: EUR, PLN, BGN, UAH.
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(Dictionary<string, decimal>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<Dictionary<string, decimal>>> GetRates(
        [FromQuery] string base_currency = "EUR",
        [FromQuery] int? year = null,
        CancellationToken ct = default)
    {
        var baseCurrency = base_currency.ToUpperInvariant();
        var supported = new HashSet<string> { "EUR", "PLN", "BGN", "UAH" };

        if (!supported.Contains(baseCurrency))
            return BadRequest(new { error = $"Unsupported base currency '{baseCurrency}'. Supported: EUR, PLN, BGN, UAH." });

        if (year.HasValue && (year.Value < 2000 || year.Value > DateTime.UtcNow.Year))
            return BadRequest(new { error = $"Invalid year '{year}'. Must be between 2000 and {DateTime.UtcNow.Year}." });

        var rates = await _rateProvider.GetRatesAsync(baseCurrency, year, ct);

        if (rates is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "Exchange rate service is temporarily unavailable." });

        return Ok(rates);
    }
}
