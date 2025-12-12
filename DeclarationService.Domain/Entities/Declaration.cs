namespace DeclarationService.Domain.Entities;

public class Declaration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int TaxYear { get; set; }
    public string CountryCode { get; set; } = "PL"; // пока дефолт
    public string Status { get; set; } = "Draft";   // Draft / Completed и т.п.
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
