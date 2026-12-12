using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.API.Extensions;

public static class HealthCheckExtensions
{
    private const string HealthEndpointPath = "/health";
    private const string DatabaseCheckName = "database";

    public static IServiceCollection AddApplicationHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>(DatabaseCheckName);

        return services;
    }

    /// <summary>
    /// Maps <c>GET /health</c>. Returns 200 when every check is healthy and 503 otherwise,
    /// with only check names, statuses and descriptions in the body.
    /// </summary>
    public static IEndpointConventionBuilder MapApplicationHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapHealthChecks(HealthEndpointPath, new HealthCheckOptions
        {
            ResponseWriter = WriteHealthReportAsync
        });
    }

    private static Task WriteHealthReportAsync(HttpContext context, HealthReport report)
    {
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description
            })
        };

        return context.Response.WriteAsJsonAsync(response);
    }
}
