using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public interface ICountryTaxCalculator
{
    bool CanHandle(string countryCode);
    TaxCalculationResult Calculate(TaxProfile profile);
}
