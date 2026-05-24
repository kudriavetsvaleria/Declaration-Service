using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public interface ICountryTaxCalculator
{
    string BaseCurrency { get; }
    bool CanHandle(string countryCode);
    TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates);
}
