using System.Text.Json;
using DeclarationService.Application.Tax;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DeclarationService.Infrastructure.ExchangeRates;

/// <summary>
/// Fetches live exchange rates from Frankfurter (EUR/non-UAH) and NBU (UAH).
/// Uses IHttpClientFactory so the service can be registered as Singleton safely —
/// no captured HttpClient or Transient dependency issue.
/// </summary>
public class ExchangeRateService : IExchangeRateProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ExchangeRateService> _logger;
    private readonly string _frankfurterUrl;
    private readonly string _nbuUrl;
    private readonly int _cacheTtlMinutes;

    public ExchangeRateService(
        IHttpClientFactory httpClientFactory,
        IMemoryCache cache,
        ILogger<ExchangeRateService> logger,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _cache             = cache;
        _logger            = logger;
        _frankfurterUrl    = configuration["ExchangeRates:FrankfurterUrl"] ?? "https://api.frankfurter.app";
        _nbuUrl            = configuration["ExchangeRates:NbuUrl"]
                             ?? "https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?json";
        _cacheTtlMinutes   = int.TryParse(configuration["ExchangeRates:CacheTtlMinutes"], out var ttl)
                             ? ttl : 60;
    }

    public async Task<Dictionary<string, decimal>?> GetRatesAsync(string baseCurrency, CancellationToken ct = default)
    {
        var cacheKey = $"exchange_rates_{baseCurrency}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, decimal>? cached))
            return cached;

        try
        {
            Dictionary<string, decimal>? rates;

            if (baseCurrency == "UAH")
            {
                rates = await FetchNbuRatesAsync(ct);
            }
            else
            {
                rates = await FetchFrankfurterRatesAsync(baseCurrency, ct);

                if (rates is not null)
                {
                    // Frankfurter has no UAH; add it via NBU EUR/UAH rate
                    var uahPerEur = await FetchNbuUahPerEurAsync(ct);
                    if (uahPerEur.HasValue && uahPerEur.Value > 0)
                    {
                        var basePerEur = rates.TryGetValue("EUR", out var v) ? v
                                       : baseCurrency == "EUR" ? 1m : 0m;
                        if (basePerEur > 0)
                            rates["UAH"] = basePerEur / uahPerEur.Value;
                    }
                }
            }

            if (rates is not null)
                _cache.Set(cacheKey, rates, TimeSpan.FromMinutes(_cacheTtlMinutes));

            return rates;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch exchange rates for {BaseCurrency}", baseCurrency);
            return null;
        }
    }

    private async Task<Dictionary<string, decimal>?> FetchFrankfurterRatesAsync(string baseCurrency, CancellationToken ct)
    {
        using var http     = _httpClientFactory.CreateClient("ExchangeRates");
        using var response = await http.GetAsync($"{_frankfurterUrl}/latest?base={baseCurrency}", ct);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        if (!doc.RootElement.TryGetProperty("rates", out var ratesEl))
            return null;

        // Frankfurter returns "other-per-1-base" (e.g. base=BGN → EUR:0.51).
        // Calculators expect "base-per-1-other" (e.g. EUR:1.95583 for BGN base).
        // Invert each rate so the convention matches.
        var rates = new Dictionary<string, decimal> { [baseCurrency] = 1m };
        foreach (var prop in ratesEl.EnumerateObject())
            if (prop.Value.TryGetDecimal(out var val) && val > 0)
                rates[prop.Name] = 1m / val;

        return rates;
    }

    /// <summary>Returns UAH per 1 EUR from NBU, used to add UAH to non-UAH rate tables.</summary>
    private async Task<decimal?> FetchNbuUahPerEurAsync(CancellationToken ct)
    {
        using var http     = _httpClientFactory.CreateClient("ExchangeRates");
        using var response = await http.GetAsync(_nbuUrl, ct);
        if (!response.IsSuccessStatusCode) return null;

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("cc",   out var cc)   && cc.GetString() == "EUR" &&
                item.TryGetProperty("rate", out var rateEl) && rateEl.TryGetDecimal(out var rate))
                return rate; // UAH per 1 EUR
        }
        return null;
    }

    private async Task<Dictionary<string, decimal>?> FetchNbuRatesAsync(CancellationToken ct)
    {
        using var http     = _httpClientFactory.CreateClient("ExchangeRates");
        using var response = await http.GetAsync(_nbuUrl, ct);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var rates = new Dictionary<string, decimal> { ["UAH"] = 1m };
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("cc",   out var cc)  &&
                item.TryGetProperty("rate", out var rEl) &&
                rEl.TryGetDecimal(out var rate))
            {
                rates[cc.GetString()!] = rate;
            }
        }
        return rates;
    }
}
