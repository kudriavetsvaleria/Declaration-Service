using System;
using System.Threading;
using System.Threading.Tasks;
using DeclarationService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DeclarationService.Infrastructure.Endpoints;

public static class HealthCheckEndpoint
{
    public static void MapHealthEndpoint(this WebApplication app)
    {
        app.MapGet("/healthcheck", async (HttpContext http, CancellationToken ct) =>
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbOk = await db.Database.CanConnectAsync(ct);

            var result = new { status = dbOk ? "ok" : "error", timestamp = DateTime.UtcNow, db = dbOk };
            return dbOk ? Results.Json(result) : Results.Json(result, statusCode: 503);
        });
    }
}
