namespace DeclarationService.Application.Tax;

public interface IExchangeRateProvider
{
    /// <summary>
    /// Returns exchange rates for the given base currency.
    /// Pass <paramref name="taxYear"/> to get historical annual-average rates for that year;
    /// omit (or pass null) to get the latest available rates.
    /// </summary>
    Task<Dictionary<string, decimal>?> GetRatesAsync(
        string baseCurrency,
        int? taxYear = null,
        CancellationToken ct = default);
}
