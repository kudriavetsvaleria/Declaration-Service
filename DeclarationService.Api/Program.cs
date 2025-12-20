using DeclarationService.Application.Abstractions;
using System.Diagnostics;
using DeclarationService.Application.Services;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
using DeclarationService.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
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
// DATABASE (Entity Framework + PostgreSQL)
// =======================
// JWT Authentication
// =======================
var jwtSecret = builder.Configuration["Jwt:Secret"] ?? "your-secret-key-min-32-characters-long-for-security-purposes-please-change-in-production";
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
builder.Services.AddScoped<IDeclarationService, AppServices.DeclarationService>();
builder.Services.AddScoped<IAuthService, AppServices.AuthService>();

var app = builder.Build();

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
            // Continue anyway - might be connection issue
        }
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
