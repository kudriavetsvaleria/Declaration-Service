using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public interface ITaxCalculationService
{
    TaxCalculationResult Calculate(TaxProfile profile, string countryCode);
}
