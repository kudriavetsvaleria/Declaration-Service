namespace DeclarationService.Application.Tax;

public interface IExchangeRateProvider
{
    Task<Dictionary<string, decimal>?> GetRatesAsync(string baseCurrency, CancellationToken ct = default);
}
