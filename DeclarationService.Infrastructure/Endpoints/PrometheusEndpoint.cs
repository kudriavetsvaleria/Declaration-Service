using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DeclarationService.Application.Abstractions;
using DeclarationService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.IO;

namespace DeclarationService.Infrastructure.Endpoints;

public static class PrometheusEndpoint
{
    public static void MapPrometheusEndpoint(this WebApplication app, DateTime appStartUtc)
    {
        app.MapGet("/prometeus", async (IDeclarationRepository repo, CancellationToken ct) =>
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dbOk = await db.Database.CanConnectAsync(ct);

            int declarationsCount = 0;
            try
            {
                var list = await repo.ListAsync(ct);
                declarationsCount = list?.Count ?? 0;
            }
            catch
            {
                declarationsCount = 0;
            }

            var uptimeSeconds = (DateTime.UtcNow - appStartUtc).TotalSeconds;
            var appStartEpoch = new DateTimeOffset(appStartUtc).ToUnixTimeSeconds();

            var metrics = new List<string>
            {
                "# HELP app_uptime_seconds Uptime of the application in seconds",
                "# TYPE app_uptime_seconds gauge",
                $"app_uptime_seconds {uptimeSeconds:F0}",
                "# HELP app_start_time_seconds Start time of the application in epoch seconds",
                "# TYPE app_start_time_seconds gauge",
                $"app_start_time_seconds {appStartEpoch}",
                "# HELP declaration_count Number of declarations in the database",
                "# TYPE declaration_count gauge",
                $"declaration_count {declarationsCount}",
                "# HELP system_memory_total_bytes Total system memory in bytes",
                "# TYPE system_memory_total_bytes gauge",
                $"system_memory_total_bytes {GetTotalMemoryBytes()}",
                "# HELP system_memory_available_bytes Available system memory in bytes",
                "# TYPE system_memory_available_bytes gauge",
                $"system_memory_available_bytes {GetAvailableMemoryBytes()}",
                "# HELP system_disk_total_bytes Total disk size on root in bytes",
                "# TYPE system_disk_total_bytes gauge",
                $"system_disk_total_bytes {GetRootTotalBytes()}",
                "# HELP system_disk_available_bytes Available disk space on root in bytes",
                "# TYPE system_disk_available_bytes gauge",
                $"system_disk_available_bytes {GetRootFreeBytes()}",
                "# HELP system_memory_available_bytes Available system memory in bytes",
                "# TYPE system_memory_available_bytes gauge",
                $"system_memory_available_bytes {GetAvailableMemoryBytes()}",
                "# HELP system_disk_available_bytes Available disk space on root in bytes",
                "# TYPE system_disk_available_bytes gauge",
                $"system_disk_available_bytes {GetRootFreeBytes()}",
                "# HELP process_up Whether the process is up (1 = up)",
                "# TYPE process_up gauge",
                $"process_up {(dbOk ? 1 : 0)}"
            };

            var body = string.Join('\n', metrics) + '\n';
            return Results.Text(body, "text/plain; version=0.0.4");
        });
    }

    private static long GetAvailableMemoryBytes()
    {
        try
        {
            // Linux: read /proc/meminfo and parse MemAvailable
            var path = "/proc/meminfo";
            if (File.Exists(path))
            {
                var lines = File.ReadAllLines(path);
                foreach (var line in lines)
                {
                    if (line.StartsWith("MemAvailable:", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && long.TryParse(parts[1], out var kb))
                        {
                            return kb * 1024; // convert KB to bytes
                        }
                    }
                }
            }

            // Fallback: try to use GC info (not the same as system available)
            try
            {
                return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            }
            catch
            {
                return 0;
            }
        }
        catch
        {
            return 0;
        }
    }

    private static long GetRootFreeBytes()
    {
        try
        {
            var root = Path.GetPathRoot(Directory.GetCurrentDirectory()) ?? "/";
            var di = new DriveInfo(root);
            return di.AvailableFreeSpace;
        }
        catch
        {
            return 0;
        }
    }

    private static long GetTotalMemoryBytes()
    {
        try
        {
            var path = "/proc/meminfo";
            if (File.Exists(path))
            {
                var lines = File.ReadAllLines(path);
                foreach (var line in lines)
                {
                    if (line.StartsWith("MemTotal:", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && long.TryParse(parts[1], out var kb))
                        {
                            return kb * 1024; // KB to bytes
                        }
                    }
                }
            }

            return 0;
        }
        catch
        {
            return 0;
        }
    }

    private static long GetRootTotalBytes()
    {
        try
        {
            var root = Path.GetPathRoot(Directory.GetCurrentDirectory()) ?? "/";
            var di = new DriveInfo(root);
            return di.TotalSize;
        }
        catch
        {
            return 0;
        }
    }
}

