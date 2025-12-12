namespace DeclarationService.Infrastructure.Persistence.Entities;

public class DeclarationEntity
{
    public Guid Id { get; set; }
    public int TaxYear { get; set; }
    public string CountryCode { get; set; } = default!;
    public string Status { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
}
