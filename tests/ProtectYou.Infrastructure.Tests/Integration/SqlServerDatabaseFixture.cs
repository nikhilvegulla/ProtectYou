using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Extensions;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>
/// Creates a throwaway SQL Server database, runs every script in <c>database/</c> against it
/// (twice, to prove the scripts are re-runnable) and drops it when the test run ends.
/// The server defaults to LocalDB and can be overridden with the
/// <c>PROTECTYOU_TEST_SQLSERVER</c> environment variable (a connection string without a database).
/// </summary>
public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    public const string CollectionName = "SqlServer";

    private const string ServerEnvironmentVariable = "PROTECTYOU_TEST_SQLSERVER";
    private const string DefaultServerConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True;";

    private static readonly Regex BatchSeparator =
        new(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    private readonly string _serverConnectionString;

    public SqlServerDatabaseFixture()
    {
        _serverConnectionString =
            Environment.GetEnvironmentVariable(ServerEnvironmentVariable) ?? DefaultServerConnectionString;

        ConnectionString = new SqlConnectionStringBuilder(_serverConnectionString)
        {
            InitialCatalog = DatabaseName
        }.ConnectionString;
    }

    public string DatabaseName { get; } = $"ProtectYou_IntegrationTests_{Guid.NewGuid():N}";

    public string ConnectionString { get; }

    public static IReadOnlyList<string> ScriptPaths { get; } =
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "database"), "*.sql")
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public async Task InitializeAsync()
    {
        await using (var master = new SqlConnection(_serverConnectionString))
        {
            await master.ExecuteAsync($"CREATE DATABASE [{DatabaseName}];");
        }

        await RunScriptsAsync();
        await RunScriptsAsync();
    }

    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();

        await using var master = new SqlConnection(_serverConnectionString);
        await master.ExecuteAsync(
            $"ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{DatabaseName}];");
    }

    public ProtectYouDbContext CreateDbContext() => new(new SqlConnectionFactory(ConnectionString));

    public ServiceProvider CreateServiceProvider()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString
            })
            .Build();

        // AutoMapper 15 resolves ILoggerFactory from DI; the ASP.NET Core host registers one.
        return new ServiceCollection()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddInfrastructure(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>Runs a query on a separate, auto-committed connection (outside any unit of work).</summary>
    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new SqlConnection(ConnectionString);
        return (await connection.QueryAsync<T>(sql, parameters)).AsList();
    }

    /// <summary>Runs a command on a separate, auto-committed connection (outside any unit of work).</summary>
    public async Task<int> ExecuteAsync(string sql, object? parameters = null)
    {
        await using var connection = new SqlConnection(ConnectionString);
        return await connection.ExecuteAsync(sql, parameters);
    }

    public async Task<Guid> InsertUserAsync(UserType userType)
    {
        Guid userId = Guid.NewGuid();

        await using var connection = new SqlConnection(ConnectionString);
        await connection.ExecuteAsync(
            """
            INSERT INTO dbo.[User] (UserId, Name, Email, PhoneNumber, UserType)
            VALUES (@UserId, @Name, @Email, @PhoneNumber, @UserType);
            """,
            new
            {
                UserId = userId,
                Name = $"{userType} {userId:N}",
                Email = $"{userId:N}@example.test",
                PhoneNumber = (string?)null,
                UserType = userType
            });

        return userId;
    }

    public async Task<Guid> InsertPolicyAsync(Guid userId, decimal coverageAmount = 10_000m, string currencyCode = "GBP")
    {
        Guid policyId = Guid.NewGuid();

        await using var connection = new SqlConnection(ConnectionString);
        await connection.ExecuteAsync(
            """
            INSERT INTO dbo.Policy (PolicyId, StartDate, UserId, PolicyNumber, PolicyName, CoverageAmount, EndDate, CurrencyCode, PolicyStatus)
            VALUES (@PolicyId, '2026-01-01', @UserId, @PolicyNumber, N'Motor Comprehensive', @CoverageAmount, '2026-12-31', @CurrencyCode, @PolicyStatus);
            """,
            new
            {
                PolicyId = policyId,
                UserId = userId,
                PolicyNumber = $"POL-{policyId:N}",
                CoverageAmount = coverageAmount,
                CurrencyCode = currencyCode,
                PolicyStatus = PolicyStatus.Active
            });

        return policyId;
    }

    private async Task RunScriptsAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();

        foreach (string scriptPath in ScriptPaths)
        {
            string script = await File.ReadAllTextAsync(scriptPath);

            foreach (string batch in BatchSeparator.Split(script).Where(b => !string.IsNullOrWhiteSpace(b)))
            {
                await connection.ExecuteAsync(batch);
            }
        }
    }
}

[CollectionDefinition(SqlServerDatabaseFixture.CollectionName)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerDatabaseFixture>
{
}
