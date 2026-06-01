using DeclarationService.Domain.Entities;
using DeclarationService.Infrastructure.Persistence.Entities;

namespace DeclarationService.Infrastructure.Persistence.Mapping;

/// <summary>
/// Single source of truth for Declaration ↔ DeclarationEntity mapping.
/// </summary>
internal static class DeclarationMappingExtensions
{
    internal static DeclarationEntity ToEntity(this Declaration d) => new()
    {
        Id              = d.Id,
        UserId          = d.UserId,
        TaxYear         = d.TaxYear,
        CountryCode     = d.CountryCode,
        Status          = d.Status.ToString(),
        CreatedAtUtc    = d.CreatedAtUtc,
        UpdatedAtUtc    = d.UpdatedAtUtc,
        SubmittedAtUtc  = d.SubmittedAtUtc,
        Name            = d.Name,
        ProfileSnapshot = d.ProfileSnapshot,
        WizardStepId    = d.WizardStepId,
        VisitedSteps    = d.VisitedSteps,
    };

    internal static void UpdateFrom(this DeclarationEntity entity, Declaration d)
    {
        entity.TaxYear         = d.TaxYear;
        entity.CountryCode     = d.CountryCode;
        entity.Status          = d.Status.ToString();
        entity.UpdatedAtUtc    = d.UpdatedAtUtc;
        entity.SubmittedAtUtc  = d.SubmittedAtUtc;
        entity.Name            = d.Name;
        entity.ProfileSnapshot = d.ProfileSnapshot;
        entity.WizardStepId    = d.WizardStepId;
        entity.VisitedSteps    = d.VisitedSteps;
    }

    internal static Declaration ToDomain(this DeclarationEntity x) => new()
    {
        Id              = x.Id,
        UserId          = x.UserId,
        TaxYear         = x.TaxYear,
        CountryCode     = x.CountryCode,
        Status          = Enum.TryParse<DeclarationStatus>(x.Status, out var s) ? s : DeclarationStatus.Draft,
        CreatedAtUtc    = x.CreatedAtUtc,
        UpdatedAtUtc    = x.UpdatedAtUtc,
        SubmittedAtUtc  = x.SubmittedAtUtc,
        Name            = x.Name,
        ProfileSnapshot = x.ProfileSnapshot,
        WizardStepId    = x.WizardStepId,
        VisitedSteps    = x.VisitedSteps,
    };
}
