using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Declarations;

public record DeclarationDto(
    Guid Id,
    Guid UserId,
    int TaxYear,
    string CountryCode,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    DateTime? SubmittedAtUtc,
    string? Name,
    string? ProfileSnapshot,
    string? WizardStepId,
    string? VisitedSteps
);
