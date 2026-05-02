using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DeclarationService.Application.Abstractions;
using DeclarationService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.IO;

namespace DeclarationService.Infrastructure.Endpoints;

public static class PrometheusEndpoint
{
    public static RouteHandlerBuilder MapPrometheusEndpoint(this WebApplication app, DateTime appStartUtc)
    {
        return app.MapGet("/prometeus", async (IDeclarationRepository repo, CancellationToken ct) =>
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
            var (limit, used) = ReadCGroupMemory();
            if (limit > 0 && used >= 0)
            {
                var avail = limit - used;
                return avail > 0 ? avail : 0;
            }

            // Fallback to /proc/meminfo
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

            // Final fallback
            return 0;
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
            var (limit, used) = ReadCGroupMemory();
            if (limit > 0)
            {
                return limit;
            }

            // Fallback to /proc/meminfo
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

    private static (long limit, long used) ReadCGroupMemory()
    {
        try
        {
            // cgroup v2 (unified)
            var v2Max = "/sys/fs/cgroup/memory.max";
            var v2Current = "/sys/fs/cgroup/memory.current";
            if (File.Exists(v2Max) && File.Exists(v2Current))
            {
                var maxRaw = File.ReadAllText(v2Max).Trim();
                long limit = maxRaw == "max" ? -1 : long.Parse(maxRaw);
                var used = long.Parse(File.ReadAllText(v2Current).Trim());
                return (limit, used);
            }

            // cgroup v1
            var v1Limit = "/sys/fs/cgroup/memory/memory.limit_in_bytes";
            var v1Usage = "/sys/fs/cgroup/memory/memory.usage_in_bytes";
            if (File.Exists(v1Limit) && File.Exists(v1Usage))
            {
                var limit = long.Parse(File.ReadAllText(v1Limit).Trim());
                var used = long.Parse(File.ReadAllText(v1Usage).Trim());
                return (limit, used);
            }
        }
        catch
        {
            // ignore
        }

        return (-1, -1);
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

