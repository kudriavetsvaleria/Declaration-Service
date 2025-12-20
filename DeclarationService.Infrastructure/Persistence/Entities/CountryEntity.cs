namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность страны в базе данных
/// </summary>
public class CountryEntity
{
    public Guid CountryId { get; set; }
    public string CountryName { get; set; } = default!;
    public string CountryCode { get; set; } = default!;
    public string Currency { get; set; } = default!;
    public string TaxSystemType { get; set; } = default!;
    public decimal? IncomeTaxRates { get; set; }

    // Навигационные свойства
    public ICollection<UserEntity> Users { get; set; } = new List<UserEntity>();
    public ICollection<TaxDeclarationEntity> TaxDeclarations { get; set; } = new List<TaxDeclarationEntity>();
    public ICollection<TaxCalculationEntity> TaxCalculations { get; set; } = new List<TaxCalculationEntity>();
    public ICollection<TaxRateEntity> TaxRates { get; set; } = new List<TaxRateEntity>();
}

