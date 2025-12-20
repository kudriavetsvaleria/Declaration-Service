namespace DeclarationService.Domain.Entities;

/// <summary>
/// Промежуточный расчёт по налогам
/// </summary>
public class TaxCalculation
{
    public Guid CalculationId { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid CountryId { get; set; }
    public Guid? DeclarationId { get; set; } // Опциональная связь с декларацией
    public decimal Income { get; set; } // Доход
    public decimal TaxAmount { get; set; } // Сумма налога
    public decimal EffectiveRate { get; set; } // Ставка налога
    public DateTime CalculationDate { get; set; } = DateTime.UtcNow;
    public int TaxYear { get; set; } // Налоговый год

    // Навигационные свойства
    public User? User { get; set; }
    public Country? Country { get; set; }
    public TaxDeclaration? TaxDeclaration { get; set; }
}

