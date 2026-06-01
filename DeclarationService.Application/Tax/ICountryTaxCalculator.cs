using DeclarationService.Domain.Tax;

namespace DeclarationService.Application.Tax;

public interface ICountryTaxCalculator
{
    /// <summary>ISO 3166-1 alpha-2 country code (e.g. "BG", "PL").</summary>
    string CountryCode { get; }

    /// <summary>The base currency used for all calculations (e.g. "BGN", "PLN").</summary>
    string BaseCurrency { get; }

    TaxCalculationResult Calculate(TaxProfile profile, Dictionary<string, decimal> exchangeRates);
}
