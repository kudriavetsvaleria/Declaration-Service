using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Declarations;

public record DeclarationDto(
    Guid Id,
    Guid UserId,
    int TaxYear,
    string CountryCode,
    string Status, // Serialized as string for API
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    DateTime? SubmittedAtUtc
);
