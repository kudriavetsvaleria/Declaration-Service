using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public class TaxCalculationService : ITaxCalculationService
{
    private readonly IReadOnlyDictionary<string, ICountryTaxCalculator> _calculators;
    private readonly IExchangeRateProvider _rateProvider;

    public TaxCalculationService(
        IEnumerable<ICountryTaxCalculator> calculators,
        IExchangeRateProvider rateProvider)
    {
        // Build a lookup dictionary at construction time so every Calculate call
        // is O(1) instead of O(n) scan over the calculator list.
        _calculators = calculators
            .ToDictionary(
                c => c.CountryCode.ToUpperInvariant(),
                c => c,
                StringComparer.OrdinalIgnoreCase);

        _rateProvider = rateProvider;
    }

    public async Task<TaxCalculationResult> CalculateAsync(
        TaxProfile profile, string countryCode, CancellationToken ct = default)
    {
        if (!_calculators.TryGetValue(countryCode, out var calculator))
            throw new NotSupportedException(
                $"No tax calculator found for country '{countryCode}'. " +
                $"Supported: {string.Join(", ", _calculators.Keys)}.");

        var rates = await _rateProvider.GetRatesAsync(calculator.BaseCurrency, profile.TaxYear, ct)
                    ?? new Dictionary<string, decimal>();

        return calculator.Calculate(profile, rates);
    }
}
