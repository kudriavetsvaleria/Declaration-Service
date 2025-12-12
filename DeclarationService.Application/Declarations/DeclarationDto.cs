namespace DeclarationService.Application.Declarations;

public record DeclarationDto(
    Guid Id,
    int TaxYear,
    string CountryCode,
    string Status,
    DateTime CreatedAtUtc
);
