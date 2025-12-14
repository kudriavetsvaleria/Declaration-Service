using DeclarationService.Application.Abstractions;
using System.Diagnostics;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
using DeclarationService.Infrastructure.Endpoints;
using Microsoft.EntityFrameworkCore;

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
// DI (репозитории)
// =======================
builder.Services.AddScoped<IDeclarationRepository, EfDeclarationRepository>();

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

// Простой корневой эндпоинт для проверки доступности сервиса
app.MapGet("/", () => Results.Text("Declaration Service is running"));

// Map health, metrics and up endpoints from infrastructure layer (checks DB availability)
app.MapHealthEndpoint();
app.MapPrometheusEndpoint(appStartUtc);
app.MapUpEndpoint(appStartUtc);

app.MapControllers();

app.Run();
