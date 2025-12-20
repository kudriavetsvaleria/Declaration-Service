namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность налоговой ставки в базе данных
/// </summary>
public class TaxRateEntity
{
    public Guid TaxRateId { get; set; }
    public Guid CountryId { get; set; }
    public decimal Rate { get; set; }
    public int TaxYear { get; set; }
    public string TaxBracket { get; set; } = default!;

    // Навигационные свойства
    public CountryEntity? Country { get; set; }
}

