namespace DeclarationService.Application.Declarations;

public record UpdateDeclarationRequest(
    int TaxYear,
    string CountryCode,
    string? Name = null,
    string? ProfileSnapshot = null,
    string? WizardStepId = null,
    string? VisitedSteps = null
);
