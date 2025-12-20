namespace DeclarationService.Domain.Entities;

/// <summary>
/// Налоговая ставка для страны
/// </summary>
public class TaxRate
{
    public Guid TaxRateId { get; set; } = Guid.NewGuid();
    public Guid CountryId { get; set; }
    public decimal Rate { get; set; } // Ставка налога
    public int TaxYear { get; set; } // Год налоговой ставки
    public string TaxBracket { get; set; } = string.Empty; // Налоговый диапазон (например, "до 30,000 EUR", "выше 30,000 EUR")

    // Навигационные свойства
    public Country? Country { get; set; }
}

