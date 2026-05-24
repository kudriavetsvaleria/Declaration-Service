namespace DeclarationService.Infrastructure.Persistence.Entities;

public class DeclarationEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public int TaxYear { get; set; }
    public string CountryCode { get; set; } = default!;
    public string Status { get; set; } = "Draft";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public string? Name { get; set; }
    public string? ProfileSnapshot { get; set; }
    public string? WizardStepId { get; set; }
    public string? VisitedSteps { get; set; }
}

