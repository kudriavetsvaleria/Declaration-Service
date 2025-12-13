using DeclarationService.Domain.Entities;

namespace DeclarationService.Application.Declarations;

public record DeclarationDto(
    Guid Id,
    int TaxYear,
    string CountryCode,
    string Status, // Serialized as string for API
    DateTime CreatedAtUtc
);
