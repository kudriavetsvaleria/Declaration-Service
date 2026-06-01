using DeclarationService.Application.Abstractions;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace DeclarationService.Api.Extensions;

internal static class PersistenceExtensions
{
    internal static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddScoped<IUserRepository,                    EfUserRepository>();
        services.AddScoped<IDeclarationRepository,             EfDeclarationRepository>();
        services.AddScoped<IRefreshTokenRepository,            EfRefreshTokenRepository>();
        services.AddScoped<ILanguagePreferenceRepository,      EfLanguagePreferenceRepository>();
        services.AddScoped<IEmailVerificationTokenRepository,  EfEmailVerificationTokenRepository>();
        services.AddScoped<IPasswordResetTokenRepository,      EfPasswordResetTokenRepository>();

        return services;
    }
}
