using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public interface ITaxCalculationService
{
    Task<TaxCalculationResult> CalculateAsync(TaxProfile profile, string countryCode, CancellationToken ct = default);
}
