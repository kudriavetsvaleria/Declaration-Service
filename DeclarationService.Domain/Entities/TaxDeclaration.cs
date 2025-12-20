namespace DeclarationService.Domain.Entities;

/// <summary>
/// Подана налоговая декларация
/// </summary>
public class TaxDeclaration
{
    public Guid DeclarationId { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid CountryId { get; set; }
    public decimal Income { get; set; } // Годовой доход
    public decimal TaxAmount { get; set; } // Сумма налога
    public decimal EffectiveRate { get; set; } // Эффективная ставка налога
    public DateTime SubmissionDate { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Не подана"; // "Подана", "Не подана"

    // Навигационные свойства
    public User? User { get; set; }
    public Country? Country { get; set; }
    public ICollection<TaxCalculation> TaxCalculations { get; set; } = new List<TaxCalculation>();
}

