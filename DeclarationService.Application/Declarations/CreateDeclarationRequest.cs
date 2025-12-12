namespace DeclarationService.Application.Declarations;

public record CreateDeclarationRequest(
    int TaxYear,
    string CountryCode
);
