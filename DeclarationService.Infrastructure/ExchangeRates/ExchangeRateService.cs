using System.Text.Json;
using DeclarationService.Application.Tax;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DeclarationService.Infrastructure.ExchangeRates;

public class ExchangeRateService : IExchangeRateProvider
{
    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly ILogger<ExchangeRateService> _logger;
    private readonly string _frankfurterUrl;
    private readonly string _nbuUrl;
    private readonly int _cacheTtlMinutes;

    public ExchangeRateService(
        HttpClient http,
        IMemoryCache cache,
        ILogger<ExchangeRateService> logger,
        IConfiguration configuration)
    {
        _http = http;
        _cache = cache;
        _logger = logger;
        _frankfurterUrl = configuration["ExchangeRates:FrankfurterUrl"] ?? "https://api.frankfurter.app";
        _nbuUrl = configuration["ExchangeRates:NbuUrl"] ?? "https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?json";
        _cacheTtlMinutes = int.TryParse(configuration["ExchangeRates:CacheTtlMinutes"], out var ttl) ? ttl : 60;
    }

    public async Task<Dictionary<string, decimal>?> GetRatesAsync(string baseCurrency, CancellationToken ct = default)
    {
        var cacheKey = $"exchange_rates_{baseCurrency}";

        if (_cache.TryGetValue(cacheKey, out Dictionary<string, decimal>? cached))
            return cached;

        try
        {
            var rates = baseCurrency == "UAH"
                ? await FetchNbuRatesAsync(ct)
                : await FetchFrankfurterRatesAsync(baseCurrency, ct);

            if (rates is not null)
                _cache.Set(cacheKey, rates, TimeSpan.FromMinutes(_cacheTtlMinutes));

            return rates;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch exchange rates for base currency {BaseCurrency}", baseCurrency);
            return null;
        }
    }

    private async Task<Dictionary<string, decimal>?> FetchFrankfurterRatesAsync(string baseCurrency, CancellationToken ct)
    {
        var url = $"{_frankfurterUrl}/latest?base={baseCurrency}";
        using var response = await _http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        if (!doc.RootElement.TryGetProperty("rates", out var ratesElement))
            return null;

        var rates = new Dictionary<string, decimal> { [baseCurrency] = 1m };
        foreach (var prop in ratesElement.EnumerateObject())
        {
            if (prop.Value.TryGetDecimal(out var value))
                rates[prop.Name] = value;
        }
        return rates;
    }

    private async Task<Dictionary<string, decimal>?> FetchNbuRatesAsync(CancellationToken ct)
    {
        using var response = await _http.GetAsync(_nbuUrl, ct);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        // NBU returns array of { "cc": "USD", "rate": 41.7, ... }
        var rates = new Dictionary<string, decimal> { ["UAH"] = 1m };
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("cc", out var cc) &&
                item.TryGetProperty("rate", out var rateEl) &&
                rateEl.TryGetDecimal(out var rate))
            {
                rates[cc.GetString()!] = rate;
            }
        }
        return rates;
    }
}
