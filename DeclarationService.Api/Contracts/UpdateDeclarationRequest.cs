using System.ComponentModel.DataAnnotations;

namespace DeclarationService.Api.Contracts;

public record UpdateDeclarationRequest(
    [property: Range(2000, 2100)] int TaxYear,
    [property: Required, MinLength(2), MaxLength(2)] string CountryCode
);
