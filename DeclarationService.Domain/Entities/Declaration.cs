namespace DeclarationService.Domain.Entities;

public class Declaration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int TaxYear { get; set; }
    public string CountryCode { get; set; } = "PL";
    public DeclarationStatus Status { get; set; } = DeclarationStatus.Draft;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
