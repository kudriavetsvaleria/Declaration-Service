using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public class TaxCalculationService : ITaxCalculationService
{
    private readonly IEnumerable<ICountryTaxCalculator> _calculators;
    private readonly IExchangeRateProvider _rateProvider;

    public TaxCalculationService(IEnumerable<ICountryTaxCalculator> calculators, IExchangeRateProvider rateProvider)
    {
        _calculators = calculators;
        _rateProvider = rateProvider;
    }

    public async Task<TaxCalculationResult> CalculateAsync(TaxProfile profile, string countryCode, CancellationToken ct = default)
    {
        var calculator = _calculators.FirstOrDefault(c => c.CanHandle(countryCode))
            ?? throw new NotSupportedException($"No tax calculator found for country '{countryCode}'.");

        var rates = await _rateProvider.GetRatesAsync(calculator.BaseCurrency, ct)
            ?? new Dictionary<string, decimal>();

        return calculator.Calculate(profile, rates);
    }
}
