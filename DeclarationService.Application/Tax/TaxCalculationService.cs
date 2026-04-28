using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public class TaxCalculationService : ITaxCalculationService
{
    private readonly IEnumerable<ICountryTaxCalculator> _calculators;

    public TaxCalculationService(IEnumerable<ICountryTaxCalculator> calculators)
    {
        _calculators = calculators;
    }

    public TaxCalculationResult Calculate(TaxProfile profile, string countryCode)
    {
        var calculator = _calculators.FirstOrDefault(c => c.CanHandle(countryCode))
            ?? throw new NotSupportedException($"No tax calculator found for country '{countryCode}'.");

        return calculator.Calculate(profile);
    }
}
