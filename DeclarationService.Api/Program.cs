using DeclarationService.Api.Extensions;
using DeclarationService.Api.Infrastructure;
using DeclarationService.Infrastructure.Endpoints;
using DeclarationService.Infrastructure.Persistence;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header. Enter 'Bearer {token}'",
        Name        = "Authorization",
        In          = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type        = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme      = "Bearer"
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id   = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services
    .AddFrontendCors(builder.Configuration)
    .AddApiRateLimiting()
    .AddJwtAuthentication(builder.Configuration, builder.Environment)
    .AddPersistence(builder.Configuration)
    .AddApplicationServices(builder.Configuration);

// Trust reverse proxies (Nginx, Cloudflare) for real client IP — required for rate limiting.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ─────────────────────────────────────────────────────────────────────────────
var app = builder.Build();
var logger = app.Services.GetRequiredService<ILogger<Program>>();
var appStartUtc = DateTime.UtcNow;

// ── Database setup ────────────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await db.Database.MigrateAsync();
        logger.LogInformation("Database migrations applied.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Migration failed — attempting EnsureCreated fallback.");
        try { db.Database.EnsureCreated(); }
        catch (Exception ex2) { logger.LogError(ex2, "EnsureCreated also failed."); }
    }
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await DbSeeder.SeedAsync(db, app.Configuration, app.Environment);
        logger.LogInformation("Database seed completed.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database seed failed.");
    }
}

// ── Middleware pipeline ───────────────────────────────────────────────────────
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors(CorsExtensions.FrontendPolicy);
app.UseMiddleware<DeclarationService.Api.Middleware.SecurityHeadersMiddleware>();
app.UseMiddleware<DeclarationService.Api.Middleware.GlobalExceptionHandlerMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// ── Endpoints ─────────────────────────────────────────────────────────────────
app.MapGet("/", () => Results.Text("Declaration Service is running"));
app.MapHealthEndpoint();
app.MapUpEndpoint(appStartUtc);

var metricsEndpoint = app.MapPrometheusEndpoint(appStartUtc);
if (!app.Environment.IsDevelopment())
    metricsEndpoint.RequireAuthorization(p => p.RequireRole("Admin"));

app.MapControllers();

app.Run();
