namespace DeclarationService.Domain.Entities;

/// <summary>
/// Страна, для которой можно подать декларацию
/// </summary>
public class Country
{
    public Guid CountryId { get; set; } = Guid.NewGuid();
    public string CountryName { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty; // ISO 3166-1 alpha-2 (например, "PL", "DE", "UA")
    public string Currency { get; set; } = string.Empty; // Например, PLN, EUR, USD
    public string TaxSystemType { get; set; } = string.Empty; // Тип налогообложения
    public decimal? IncomeTaxRates { get; set; } // Базовая ставка налога

    // Навигационные свойства
    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<TaxDeclaration> TaxDeclarations { get; set; } = new List<TaxDeclaration>();
    public ICollection<TaxCalculation> TaxCalculations { get; set; } = new List<TaxCalculation>();
    public ICollection<TaxRate> TaxRates { get; set; } = new List<TaxRate>();
}

