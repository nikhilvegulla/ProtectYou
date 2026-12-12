using System.Data.Common;
using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ProtectYou.Infrastructure.Data;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private const string ConnectivityQuery = "SELECT 1;";

    private readonly IDbConnectionFactory _connectionFactory;

    public DatabaseHealthCheck(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using DbConnection connection = _connectionFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            int result = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(ConnectivityQuery, cancellationToken: cancellationToken));

            return result == 1
                ? HealthCheckResult.Healthy("Database connection succeeded.")
                : HealthCheckResult.Unhealthy("Database returned an unexpected result.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The exception is kept on the result for server-side logging; the description is what clients see.
            return HealthCheckResult.Unhealthy("Database connection failed.", exception);
        }
    }
}
