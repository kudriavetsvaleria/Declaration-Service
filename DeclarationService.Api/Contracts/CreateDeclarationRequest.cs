namespace DeclarationService.Api.Contracts;

public record CreateDeclarationRequest(
    int TaxYear,
    string CountryCode
);

