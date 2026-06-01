using DeclarationService.Application.Abstractions;
using DeclarationService.Application.Services;
using DeclarationService.Application.Tax;
using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Infrastructure.ExchangeRates;
using DeclarationService.Infrastructure.Services;
using Resend;
using AppServices = DeclarationService.Application.Services;

namespace DeclarationService.Api.Extensions;

internal static class ApplicationServicesExtensions
{
    internal static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Application-layer services
        services.AddScoped<IDeclarationService,        AppServices.DeclarationService>();
        services.AddScoped<IAuthService,               AppServices.AuthService>();
        services.AddScoped<ILanguagePreferenceService, AppServices.LanguagePreferenceService>();

        // Google OAuth — named HttpClient (avoids transient-in-singleton capture problem)
        services.AddHttpClient("GoogleUserInfo", c =>
        {
            c.BaseAddress = new Uri("https://www.googleapis.com/");
            c.Timeout     = TimeSpan.FromSeconds(10);
        });

        // Named client for exchange rates (used by ExchangeRateService via IHttpClientFactory)
        services.AddHttpClient("ExchangeRates", c =>
        {
            c.Timeout = TimeSpan.FromSeconds(15);
        });

        // Email (Resend)
        services.AddOptions();
        services.AddHttpClient<ResendClient>();
        services.Configure<ResendClientOptions>(o =>
        {
            o.ApiToken = configuration["Resend:ApiToken"] ?? string.Empty;
        });
        services.AddTransient<IResend, ResendClient>();
        services.AddScoped<IEmailService, ResendEmailService>();

        // Tax engine — safe as Singleton because ExchangeRateService uses IHttpClientFactory
        services.AddMemoryCache();
        services.AddSingleton<IExchangeRateProvider, ExchangeRateService>();
        services.AddSingleton<ICountryTaxCalculator, BulgariaCalculator>();
        services.AddSingleton<ICountryTaxCalculator, PolandCalculator>();
        services.AddSingleton<ICountryTaxCalculator, GermanyCalculator>();
        services.AddSingleton<ICountryTaxCalculator, FranceCalculator>();
        services.AddSingleton<ICountryTaxCalculator, SpainCalculator>();
        services.AddSingleton<ICountryTaxCalculator, UkraineCalculator>();
        services.AddSingleton<ITaxCalculationService, TaxCalculationService>();

        return services;
    }
}
