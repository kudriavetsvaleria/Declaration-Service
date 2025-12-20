namespace DeclarationService.Api.Contracts;

public record UpdateDeclarationRequest(
    int TaxYear,
    string CountryCode
);

