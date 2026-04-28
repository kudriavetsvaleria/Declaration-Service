namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность налогового расчёта в базе данных
/// </summary>
public class TaxCalculationEntity
{
    public Guid CalculationId { get; set; }
    public Guid UserId { get; set; }
    public Guid CountryId { get; set; }
    public Guid? DeclarationId { get; set; }
    public decimal Income { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal EffectiveRate { get; set; }
    public DateTime CalculationDate { get; set; }
    public int TaxYear { get; set; }

    /// Full JSON snapshot of TaxCalculationResult produced by the backend engine.
    public string? CalculationSnapshot { get; set; }

    // Навигационные свойства
    public UserEntity? User { get; set; }
    public CountryEntity? Country { get; set; }
    public TaxDeclarationEntity? TaxDeclaration { get; set; }
}

