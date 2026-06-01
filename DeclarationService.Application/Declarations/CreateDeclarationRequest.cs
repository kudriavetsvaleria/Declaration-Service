using System.ComponentModel.DataAnnotations;

namespace DeclarationService.Application.Declarations;

public record CreateDeclarationRequest
{
    [Range(2000, 2100)]
    public int TaxYear { get; init; }

    [Required, StringLength(2, MinimumLength = 2)]
    public string CountryCode { get; init; } = string.Empty;

    public string? Name            { get; init; }
    public string? ProfileSnapshot { get; init; }
    public string? WizardStepId   { get; init; }
    public string? VisitedSteps   { get; init; }

    // Positional constructor kept for backward compatibility with existing call sites.
    public CreateDeclarationRequest(
        int taxYear,
        string countryCode,
        string? name            = null,
        string? profileSnapshot = null,
        string? wizardStepId    = null,
        string? visitedSteps    = null)
    {
        TaxYear         = taxYear;
        CountryCode     = countryCode;
        Name            = name;
        ProfileSnapshot = profileSnapshot;
        WizardStepId    = wizardStepId;
        VisitedSteps    = visitedSteps;
    }
}
