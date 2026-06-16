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

    public async Task<Dictionary<string, decimal>?> GetRatesAsync(
        string baseCurrency,
        int? taxYear = null,
        CancellationToken ct = default)
    {
        var cacheKey = $"exchange_rates_{baseCurrency}_{taxYear ?? 0}";
        if (_cache.TryGetValue(cacheKey, out Dictionary<string, decimal>? cached))
            return cached;

        try
        {
            Dictionary<string, decimal>? rates;

            if (baseCurrency == "UAH")
            {
                rates = await FetchNbuRatesAsync(taxYear, ct);
            }
            else
            {
                rates = await FetchFrankfurterRatesAsync(baseCurrency, taxYear, ct);

                if (rates is not null)
                {
                    var uahPerEur = await FetchNbuUahPerEurAsync(taxYear, ct);
                    if (uahPerEur.HasValue && uahPerEur.Value > 0)
                    {
                        var basePerEur = rates.TryGetValue("EUR", out var v) ? v
                                       : baseCurrency == "EUR" ? 1m : 0m;
                        if (basePerEur > 0)
                            rates["UAH"] = basePerEur / uahPerEur.Value;
                    }
                }
            }

            // Historical rates are cached longer — they won't change.
            var ttl = taxYear.HasValue && taxYear.Value < DateTime.UtcNow.Year
                ? TimeSpan.FromHours(24)
                : TimeSpan.FromMinutes(_cacheTtlMinutes);

            if (rates is not null)
                _cache.Set(cacheKey, rates, ttl);

            return rates;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch exchange rates for {BaseCurrency} year={Year}", baseCurrency, taxYear);
            return null;
        }
    }

    private async Task<Dictionary<string, decimal>?> FetchFrankfurterRatesAsync(
        string baseCurrency, int? taxYear, CancellationToken ct)
    {
        var currentYear = DateTime.UtcNow.Year;
        // For past complete years use July 1 as a proxy for the annual average.
        var dateSegment = taxYear.HasValue && taxYear.Value < currentYear
            ? $"{taxYear.Value}-07-01"
            : "latest";

        using var http     = _httpClientFactory.CreateClient("ExchangeRates");
        using var response = await http.GetAsync($"{_frankfurterUrl}/{dateSegment}?base={baseCurrency}", ct);
        response.EnsureSuccessStatusCode();

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        if (!doc.RootElement.TryGetProperty("rates", out var ratesEl))
            return null;

        // Frankfurter returns "other-per-1-base" (e.g. base=BGN → EUR:0.51).
        // Calculators expect "base-per-1-other" (e.g. EUR:1.95583 for BGN base).
        var rates = new Dictionary<string, decimal> { [baseCurrency] = 1m };
        foreach (var prop in ratesEl.EnumerateObject())
            if (prop.Value.TryGetDecimal(out var val) && val > 0)
                rates[prop.Name] = 1m / val;

        return rates;
    }

    /// <summary>Returns UAH per 1 EUR from NBU for the given year (or latest if null).</summary>
    private async Task<decimal?> FetchNbuUahPerEurAsync(int? taxYear, CancellationToken ct)
    {
        using var http = _httpClientFactory.CreateClient("ExchangeRates");
        var currentYear = DateTime.UtcNow.Year;

        if (taxYear.HasValue && taxYear.Value < currentYear)
        {
            // Annual average — all daily EUR rates for that year
            var url = $"https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?valcode=EUR&year={taxYear.Value}&json";
            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return null;

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var items = doc.RootElement.EnumerateArray().ToList();
            if (items.Count == 0) return null;

            var sum = 0m;
            var count = 0;
            foreach (var item in items)
            {
                if (item.TryGetProperty("rate", out var rEl) && rEl.TryGetDecimal(out var r))
                { sum += r; count++; }
            }
            return count > 0 ? sum / count : null;
        }
        else
        {
            using var response = await http.GetAsync(_nbuUrl, ct);
            if (!response.IsSuccessStatusCode) return null;

            using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.TryGetProperty("cc",   out var cc)   && cc.GetString() == "EUR" &&
                    item.TryGetProperty("rate", out var rateEl) && rateEl.TryGetDecimal(out var rate))
                    return rate;
            }
            return null;
        }
    }

    private async Task<Dictionary<string, decimal>?> FetchNbuRatesAsync(int? taxYear, CancellationToken ct)
    {
        using var http = _httpClientFactory.CreateClient("ExchangeRates");
        var currentYear = DateTime.UtcNow.Year;

        string url;
        bool isHistorical = taxYear.HasValue && taxYear.Value < currentYear;

        if (isHistorical)
        {
            // We'll fetch each major currency's annual average separately.
            // NBU supports ?valcode=XXX&year=YYYY for this purpose.
            var currencies = new[] { "EUR", "USD", "GBP", "PLN", "CZK" };
            var rates = new Dictionary<string, decimal> { ["UAH"] = 1m };

            foreach (var cur in currencies)
            {
                try
                {
                    var curUrl = $"https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?valcode={cur}&year={taxYear!.Value}&json";
                    using var resp = await http.GetAsync(curUrl, ct);
                    if (!resp.IsSuccessStatusCode) continue;

                    using var stream = await resp.Content.ReadAsStreamAsync(ct);
                    using var doc    = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                    var items = doc.RootElement.EnumerateArray().ToList();
                    if (items.Count == 0) continue;

                    var sum = 0m; var count = 0;
                    foreach (var item in items)
                    {
                        if (item.TryGetProperty("rate", out var rEl) && rEl.TryGetDecimal(out var r))
                        { sum += r; count++; }
                    }
                    if (count > 0) rates[cur] = sum / count;
                }
                catch { /* skip this currency on error */ }
            }
            return rates;
        }
        else
        {
            url = _nbuUrl;
            using var response = await http.GetAsync(url, ct);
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
}
