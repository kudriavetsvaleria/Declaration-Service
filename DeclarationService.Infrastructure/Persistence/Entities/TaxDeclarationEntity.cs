namespace DeclarationService.Infrastructure.Persistence.Entities;

/// <summary>
/// Сущность налоговой декларации в базе данных
/// </summary>
public class TaxDeclarationEntity
{
    public Guid DeclarationId { get; set; }
    public Guid UserId { get; set; }
    public Guid CountryId { get; set; }
    public decimal Income { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal EffectiveRate { get; set; }
    public DateTime SubmissionDate { get; set; }
    public string Status { get; set; } = default!;

    // Навигационные свойства
    public UserEntity? User { get; set; }
    public CountryEntity? Country { get; set; }
    public ICollection<TaxCalculationEntity> TaxCalculations { get; set; } = new List<TaxCalculationEntity>();
}

