using DeclarationService.Application.Abstractions;
using System.Diagnostics;
using DeclarationService.Application.Services;
using DeclarationService.Application.Tax;
using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
using DeclarationService.Infrastructure.Services;
using DeclarationService.Infrastructure.Endpoints;
using DeclarationService.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Resend;
using AppServices = DeclarationService.Application.Services;

var builder = WebApplication.CreateBuilder(args);

// Controllers + Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// CORS (разрешаем фронту обращаться к API)
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173", "https://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// =======================
// JWT Authentication
// =======================
var jwtSecret = builder.Configuration["Jwt:Secret"]
    ?? throw new InvalidOperationException(
        "JWT secret is not configured. Set the 'Jwt:Secret' key or the 'JWT__Secret' environment variable.");

if (!builder.Environment.IsDevelopment() && jwtSecret.StartsWith("DEV_ONLY"))
    throw new InvalidOperationException(
        "JWT secret is a development placeholder. Set 'JWT__Secret' environment variable before deploying.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "DeclarationService";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "DeclarationService";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();

// =======================
// DATABASE (Entity Framework + PostgreSQL)
// =======================
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// =======================
// DI (репозитории и сервисы)
// =======================
// REPOSITORIES & SERVICES
builder.Services.AddScoped<IUserRepository, EfUserRepository>();
builder.Services.AddScoped<IDeclarationRepository, EfDeclarationRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, EfRefreshTokenRepository>();
builder.Services.AddScoped<IDeclarationService, AppServices.DeclarationService>();
builder.Services.AddScoped<IAuthService, AppServices.AuthService>();

// Email service (Resend)
builder.Services.AddOptions();
builder.Services.AddHttpClient<ResendClient>();
builder.Services.Configure<ResendClientOptions>(o =>
{
    o.ApiToken = builder.Configuration["Resend:ApiToken"] ?? string.Empty;
});
builder.Services.AddTransient<IResend, ResendClient>();
builder.Services.AddScoped<IEmailService, ResendEmailService>();

// Tax calculation engine
builder.Services.AddSingleton<ICountryTaxCalculator, BulgariaCalculator>();
builder.Services.AddSingleton<ICountryTaxCalculator, PolandCalculator>();
builder.Services.AddSingleton<ITaxCalculationService, TaxCalculationService>();

var app = builder.Build();

static async Task<bool> HasCoreTablesAsync(AppDbContext db)
{
    try
    {
        await db.Database.OpenConnectionAsync();
        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.CommandText = """
            SELECT
                to_regclass('public."Users"') IS NOT NULL
                AND to_regclass('public."Countries"') IS NOT NULL
                AND to_regclass('public."Declarations"') IS NOT NULL
                AND EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_name = 'Users'
                      AND column_name = 'Username'
                )
                AND EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_name = 'Users'
                      AND column_name = 'EmailVerificationExpires'
                );
            """;
        var result = await cmd.ExecuteScalarAsync();
        return result is bool ok && ok;
    }
    catch
    {
        return false;
    }
    finally
    {
        await db.Database.CloseConnectionAsync();
    }
}

// Время старта приложения для метрик
var appStartUtc = DateTime.UtcNow;

// =======================
// DATABASE MIGRATIONS (Auto-apply in Development)
// =======================
if (app.Environment.IsDevelopment())
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            db.Database.Migrate();
            Console.WriteLine("Database migrations applied successfully.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error applying migrations: {ex.Message}");
            // Fallback for local PostgreSQL setups where old migrations are provider-incompatible.
            try
            {
                db.Database.EnsureCreated();
                Console.WriteLine("Database schema created with EnsureCreated fallback.");
            }
            catch (Exception ensureEx)
            {
                Console.WriteLine($"EnsureCreated fallback failed: {ensureEx.Message}");
            }
        }

        // If migration history exists but base tables are missing, rebuild schema for local dev.
        if (!await HasCoreTablesAsync(db))
        {
            Console.WriteLine("Core tables are missing. Recreating local development schema...");
            try
            {
                db.Database.EnsureDeleted();
                db.Database.EnsureCreated();
                Console.WriteLine("Development schema recreated successfully.");
            }
            catch (Exception recreateEx)
            {
                Console.WriteLine($"Failed to recreate development schema: {recreateEx.Message}");
            }
        }
    }
}

// Base seed for local/dev usage: countries, admin user, and Poland test declarations.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await DbSeeder.SeedAsync(db);
        Console.WriteLine("Database seed completed.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Database seed failed: {ex.Message}");
    }
}

// =======================
// MIDDLEWARE
// =======================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// В development режиме не используем HTTPS редирект, чтобы фронтенд мог подключаться по HTTP
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");

// Global exception handler
app.UseMiddleware<DeclarationService.Api.Middleware.GlobalExceptionHandlerMiddleware>();

// Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// Простой корневой эндпоинт для проверки доступности сервиса
app.MapGet("/", () => Results.Text("Declaration Service is running"));

// Map health, metrics and up endpoints from infrastructure layer (checks DB availability)
app.MapHealthEndpoint();
app.MapPrometheusEndpoint(appStartUtc);
app.MapUpEndpoint(appStartUtc);

app.MapControllers();

app.Run();
