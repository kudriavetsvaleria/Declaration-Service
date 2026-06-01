namespace DeclarationService.Api.Extensions;

internal static class CorsExtensions
{
    internal const string FrontendPolicy = "Frontend";

    internal static IServiceCollection AddFrontendCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var allowedOrigins = configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>()
            ?? ["http://localhost:5173", "https://localhost:5173"];

        services.AddCors(options =>
        {
            options.AddPolicy(FrontendPolicy, policy => policy
                .WithOrigins(allowedOrigins)
                .WithHeaders("Content-Type", "Authorization")
                .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
                .AllowCredentials());
        });

        return services;
    }
}
