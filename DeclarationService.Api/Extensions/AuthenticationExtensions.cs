using System.Text;
using DeclarationService.Application.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace DeclarationService.Api.Extensions;

internal static class AuthenticationExtensions
{
    internal static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var jwtSecret = configuration["Jwt:Secret"]
            ?? throw new InvalidOperationException(
                "JWT secret is not configured. Set 'Jwt:Secret' or 'JWT__Secret' environment variable.");

        if (!environment.IsDevelopment() && jwtSecret.StartsWith("DEV_ONLY"))
            throw new InvalidOperationException(
                "JWT secret is a development placeholder. Set 'JWT__Secret' before deploying.");

        if (jwtSecret.Length < 32)
            throw new InvalidOperationException(
                "JWT secret must be at least 32 characters long for HMAC-SHA256.");

        // Bind JwtOptions so Application services use IOptions<JwtOptions> instead of IConfiguration.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var issuer   = configuration["Jwt:Issuer"]   ?? "DeclarationService";
        var audience = configuration["Jwt:Audience"] ?? "DeclarationService";

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                    ValidateIssuer           = true,
                    ValidIssuer              = issuer,
                    ValidateAudience         = true,
                    ValidAudience            = audience,
                    ValidateLifetime         = true,
                    ClockSkew                = TimeSpan.Zero
                };
            });

        services.AddAuthorization();
        return services;
    }
}
