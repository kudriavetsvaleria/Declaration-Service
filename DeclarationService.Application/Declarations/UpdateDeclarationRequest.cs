namespace DeclarationService.Application.Declarations;

public record UpdateDeclarationRequest(
    int TaxYear,
    string CountryCode
);

