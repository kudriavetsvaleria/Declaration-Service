using DeclarationService.Application.Abstractions;
using System.Diagnostics;
using DeclarationService.Application.Services;
using DeclarationService.Application.Tax;
using DeclarationService.Application.Tax.Calculators;
using DeclarationService.Infrastructure.ExchangeRates;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
using DeclarationService.Infrastructure.Services;
using DeclarationService.Infrastructure.Endpoints;
using DeclarationService.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Threading.RateLimiting;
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

// =======================
// CORS
// =======================
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?? new[] { "http://localhost:5173", "https://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .WithHeaders("Content-Type", "Authorization")
            .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
            .AllowCredentials();
    });
});

// =======================
// RATE LIMITING (built-in ASP.NET Core 8)
// =======================
builder.Services.AddRateLimiter(options =>
{
    // Auth endpoints: 10 requests per 15 minutes per IP
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(15),
                SegmentsPerWindow = 3,
                PermitLimit = 10,
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Забагато запитів. Будь ласка, спробуйте пізніше." },
            cancellationToken);
    };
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

if (jwtSecret.Length < 32)
    throw new InvalidOperationException(
        "JWT secret must be at least 32 characters long for HMAC-SHA256.");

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
// DI
// =======================
builder.Services.AddScoped<IUserRepository, EfUserRepository>();
builder.Services.AddScoped<IDeclarationRepository, EfDeclarationRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, EfRefreshTokenRepository>();
builder.Services.AddScoped<ILanguagePreferenceRepository, EfLanguagePreferenceRepository>();
builder.Services.AddScoped<IEmailVerificationTokenRepository, EfEmailVerificationTokenRepository>();
builder.Services.AddScoped<IPasswordResetTokenRepository, EfPasswordResetTokenRepository>();
builder.Services.AddScoped<IDeclarationService, AppServices.DeclarationService>();
builder.Services.AddScoped<IAuthService, AppServices.AuthService>();
builder.Services.AddScoped<ILanguagePreferenceService, AppServices.LanguagePreferenceService>();

// Google OAuth userinfo — pooled HttpClient (used by AuthService)
builder.Services.AddHttpClient("GoogleUserInfo", c =>
{
    c.BaseAddress = new Uri("https://www.googleapis.com/");
    c.Timeout = TimeSpan.FromSeconds(10);
});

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
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient<ExchangeRateService>();
builder.Services.AddSingleton<IExchangeRateProvider, ExchangeRateService>();
builder.Services.AddSingleton<ICountryTaxCalculator, BulgariaCalculator>();
builder.Services.AddSingleton<ICountryTaxCalculator, PolandCalculator>();
builder.Services.AddSingleton<ICountryTaxCalculator, GermanyCalculator>();
builder.Services.AddSingleton<ICountryTaxCalculator, FranceCalculator>();
builder.Services.AddSingleton<ICountryTaxCalculator, SpainCalculator>();
builder.Services.AddSingleton<ICountryTaxCalculator, UkraineCalculator>();
builder.Services.AddSingleton<ITaxCalculationService, TaxCalculationService>();

// X-Forwarded-For: trust reverse proxies (Nginx, Cloudflare) for real client IP.
// This ensures rate limiting works correctly in production behind a proxy.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Clear defaults so all known proxies (local loopback etc.) are trusted.
    // In production, restrict to specific proxy IPs/networks if possible.
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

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
                AND to_regclass('public."Declarations"') IS NOT NULL
                AND EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_name = 'Users'
                      AND column_name = 'Username'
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

var appStartUtc = DateTime.UtcNow;

// =======================
// DATABASE MIGRATIONS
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

// Seed countries (all environments) + test data (development only)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await DbSeeder.SeedAsync(db, app.Configuration, app.Environment);
        Console.WriteLine("Database seed completed.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Database seed failed: {ex.Message}");
    }
}

// =======================
// MIDDLEWARE PIPELINE
// =======================
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");

// Security headers before anything else
app.UseMiddleware<DeclarationService.Api.Middleware.SecurityHeadersMiddleware>();

// Global exception handler
app.UseMiddleware<DeclarationService.Api.Middleware.GlobalExceptionHandlerMiddleware>();

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Root availability check
app.MapGet("/", () => Results.Text("Declaration Service is running"));

// Infrastructure endpoints
app.MapHealthEndpoint();

// Metrics: require Admin JWT in non-development environments
var prometheusEndpoint = app.MapPrometheusEndpoint(appStartUtc);
if (!app.Environment.IsDevelopment())
{
    prometheusEndpoint.RequireAuthorization(policy =>
        policy.RequireRole("Admin"));
}

app.MapUpEndpoint(appStartUtc);

app.MapControllers();

app.Run();
