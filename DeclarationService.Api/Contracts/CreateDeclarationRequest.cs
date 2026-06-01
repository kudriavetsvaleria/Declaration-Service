using System.ComponentModel.DataAnnotations;

namespace DeclarationService.Api.Contracts;

/// <summary>
/// Request contract for creating a declaration draft.
/// Uses an explicit record body so that Data Annotation attributes land on the
/// auto-generated PROPERTIES (not constructor parameters), which makes them
/// visible to Validator.TryValidateObject in tests and [ApiController] model validation.
/// </summary>
public record CreateDeclarationRequest
{
    [Range(2000, 2100)]
    public int TaxYear { get; init; }

    [Required, MinLength(2), MaxLength(2)]
    public string CountryCode { get; init; } = string.Empty;

    [MaxLength(255)]
    public string? Name { get; init; }

    public string? ProfileSnapshot { get; init; }

    [MaxLength(100)]
    public string? WizardStepId { get; init; }

    public string? VisitedSteps { get; init; }

    // Positional constructor — keeps all existing call sites working.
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
