using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using DeclarationService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DeclarationService.Infrastructure.Endpoints;

public static class UpEndpoint
{
    public static void MapUpEndpoint(this WebApplication app, DateTime appStartUtc)
    {
        app.MapGet("/up", async (HttpContext http, CancellationToken ct) =>
        {
            var sw = Stopwatch.StartNew();
            await Task.Yield();
            sw.Stop();

            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbOk = await db.Database.CanConnectAsync(ct);

            var microseconds = (long)(sw.ElapsedTicks * (1_000_000.0 / Stopwatch.Frequency));

            var uptime = DateTime.UtcNow - appStartUtc;
            string uptimeHuman = string.Format("{0}d {1}h {2}m {3}s",
                uptime.Days,
                (int)uptime.TotalHours % 24,
                uptime.Minutes,
                uptime.Seconds);

            var result = new
            {
                status = dbOk ? "ok" : "error",
                timestamp = DateTime.UtcNow,
                response_time = new
                {
                    microseconds = microseconds,
                    human = $"{microseconds} µs"
                },
                uptime = new
                {
                    seconds = (long)uptime.TotalSeconds,
                    human = uptimeHuman
                }
            };

            return dbOk ? Results.Json(result) : Results.Json(result, statusCode: 503);
        });
    }
}
