using System.ComponentModel.DataAnnotations;

namespace DeclarationService.Api.Contracts;

public record CreateDeclarationRequest(
    [Range(2000, 2100)] int TaxYear,
    [Required, MinLength(2), MaxLength(2)] string CountryCode,
    [MaxLength(255)] string? Name = null,
    string? ProfileSnapshot = null,
    [MaxLength(100)] string? WizardStepId = null,
    string? VisitedSteps = null
);
