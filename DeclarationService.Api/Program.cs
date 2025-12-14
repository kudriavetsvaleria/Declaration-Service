using DeclarationService.Application.Abstractions;
using DeclarationService.Infrastructure.Persistence;
using DeclarationService.Infrastructure.Persistence.Repositories;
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
// DATABASE (Entity Framework + SQL Server)
// =======================
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// =======================
// DI (репозитории)
// =======================
builder.Services.AddScoped<IDeclarationRepository, EfDeclarationRepository>();

var app = builder.Build();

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

app.MapControllers();

app.Run();
