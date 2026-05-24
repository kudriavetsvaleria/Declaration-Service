namespace DeclarationService.Domain.Entities;

public class Declaration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public int TaxYear { get; set; }
    public string CountryCode { get; set; } = "PL";
    public DeclarationStatus Status { get; set; } = DeclarationStatus.Draft;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public string? Name { get; set; }
    public string? ProfileSnapshot { get; set; }
    public string? WizardStepId { get; set; }
    public string? VisitedSteps { get; set; }
}
