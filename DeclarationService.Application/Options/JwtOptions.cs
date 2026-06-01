using System.ComponentModel.DataAnnotations;

namespace DeclarationService.Application.Options;

/// <summary>
/// Strongly-typed JWT configuration.
/// Bind via IOptions&lt;JwtOptions&gt; — never inject IConfiguration into Application services.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required, MinLength(32)]
    public string Secret { get; init; } = string.Empty;

    public string Issuer { get; init; } = "DeclarationService";

    public string Audience { get; init; } = "DeclarationService";
}
