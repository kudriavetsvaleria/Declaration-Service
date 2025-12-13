using DeclarationService.Application.Abstractions;
<<<<<<< HEAD
using System.Diagnostics;
=======
using DeclarationService.Application.Services;
>>>>>>> f663ad5 (Improved error handling)
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
using DeclarationService.Infrastructure.Endpoints;
using Microsoft.EntityFrameworkCore;
using AppServices = DeclarationService.Application.Services;

var builder = WebApplication.CreateBuilder(args);

// Controllers + Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS (разрешаем фронту обращаться к API)
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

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
builder.Services.AddScoped<IDeclarationRepository, EfDeclarationRepository>();
builder.Services.AddScoped<IDeclarationService, AppServices.DeclarationService>();

var app = builder.Build();

// Время старта приложения для метрик
var appStartUtc = DateTime.UtcNow;

// =======================
// MIDDLEWARE
// =======================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("Frontend");

<<<<<<< HEAD
// Простой корневой эндпоинт для проверки доступности сервиса
app.MapGet("/", () => Results.Text("Declaration Service is running"));

// Map health, metrics and up endpoints from infrastructure layer (checks DB availability)
app.MapHealthEndpoint();
app.MapPrometheusEndpoint(appStartUtc);
app.MapUpEndpoint(appStartUtc);
=======
// Global exception handler
app.UseMiddleware<DeclarationService.Api.Middleware.GlobalExceptionHandlerMiddleware>();
>>>>>>> f663ad5 (Improved error handling)

app.MapControllers();

app.Run();
