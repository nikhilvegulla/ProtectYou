using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProtectYou.API.Middleware;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Infrastructure.Tests.Integration;

namespace ProtectYou.API.Tests;

/// <summary>
/// Unhandled failures through the real API pipeline: every error is an RFC 7807 problem-details body with a
/// stable <c>code</c> and a <c>traceId</c>, and exception messages are never returned.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ErrorHandlingTests
{
    private const string ProblemJson = "application/problem+json";

    private readonly SqlServerDatabaseFixture _database;

    public ErrorHandlingTests(SqlServerDatabaseFixture database)
    {
        _database = database;
    }

    [Fact]
    public async Task DatabaseThatCannotBeOpened_Returns503_WithRetryAfter()
    {
        string missing = new SqlConnectionStringBuilder(_database.ConnectionString)
        {
            InitialCatalog = $"ProtectYou_Missing_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;
        await using var factory = new ClaimsApiFactory(missing);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/claims");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TimeSpan.FromSeconds(30), response.Headers.RetryAfter?.Delta);
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument problem = JsonDocument.Parse(body);
        Assert.Equal("DatabaseUnavailable", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(503, problem.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("traceId").GetString()));
        // The SQL Server message (which names the database and the login) is logged, not returned.
        Assert.DoesNotContain("Cannot open database", body);
        Assert.DoesNotContain("ProtectYou_Missing_", body);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task UnexpectedException_Returns500ProblemDetails_WithNoInternalDetails_InEveryEnvironment(string environment)
    {
        // Development also has ASP.NET Core's developer exception page (stack traces); the handler must answer first.
        var logs = new CapturingLoggerProvider();
        await using var factory = new ClaimsApiFactory(_database.ConnectionString);
        using HttpClient client = factory
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                // Added last, so it wins over appsettings.{environment}.json: the test never touches a real database.
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = _database.ConnectionString }));
                builder.ConfigureTestServices(services =>
                {
                    services.AddScoped<IClaimDetailsService, ThrowingClaimDetailsService>();
                    services.AddSingleton<ILoggerProvider>(logs);
                });
            })
            .CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/v1/claims/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument problem = JsonDocument.Parse(body);
        Assert.Equal(
            ["code", "detail", "status", "title", "traceId", "type"],
            problem.RootElement.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("UnexpectedError", problem.RootElement.GetProperty("code").GetString());
        Assert.Equal(500, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain(ThrowingClaimDetailsService.Message, body);
        Assert.DoesNotContain(nameof(InvalidOperationException), body);
        Assert.DoesNotContain(nameof(ThrowingClaimDetailsService), body);

        // The full exception is logged once, at Error, by the handler.
        CapturedLog log = Assert.Single(logs.Entries, e => e.Category == typeof(GlobalExceptionHandler).FullName);
        Assert.Equal(LogLevel.Error, log.Level);
        Assert.Equal(ThrowingClaimDetailsService.Message, log.Exception?.Message);
    }

    [Fact]
    public async Task UnavailableDatabase_IsLoggedAsAWarning_WithTheException()
    {
        var logs = new CapturingLoggerProvider();
        string missing = new SqlConnectionStringBuilder(_database.ConnectionString)
        {
            InitialCatalog = $"ProtectYou_Missing_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;
        await using var factory = new ClaimsApiFactory(missing);
        using HttpClient client = factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs)))
            .CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/v1/claims/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        CapturedLog log = Assert.Single(logs.Entries, e => e.Category == typeof(GlobalExceptionHandler).FullName);
        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.IsType<SqlException>(log.Exception);
    }

    [Fact]
    public async Task ExistingContracts_400And404_AreUnchanged()
    {
        await using var factory = new ClaimsApiFactory(_database.ConnectionString);
        using HttpClient client = factory.CreateClient();

        // 400 from model binding: ValidationProblemDetails with errors keyed by field.
        HttpResponseMessage invalid = await client.GetAsync("/api/v1/claims/not-a-guid");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(ProblemJson, invalid.Content.Headers.ContentType?.MediaType);
        using (JsonDocument problem = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync()))
        {
            Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("claimId", out _));
            Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("traceId").GetString()));
        }

        // 404 from a service result: ProblemDetails with the stable code.
        HttpResponseMessage missing = await client.GetAsync($"/api/v1/claims/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(ProblemJson, missing.Content.Headers.ContentType?.MediaType);
        using (JsonDocument problem = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()))
        {
            Assert.Equal("ClaimNotFound", problem.RootElement.GetProperty("code").GetString());
            Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("traceId").GetString()));
        }
    }

    [Fact]
    public async Task UnknownRoute_Returns404ProblemDetails()
    {
        await using var factory = new ClaimsApiFactory(_database.ConnectionString);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/v1/no-such-resource");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
    }

    private sealed record CapturedLog(string Category, LogLevel Level, Exception? Exception);

    /// <summary>Collects log entries written while the test host runs.</summary>
    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<CapturedLog> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Logger(categoryName, Entries);

        public void Dispose()
        {
        }

        private sealed class Logger(string category, ConcurrentQueue<CapturedLog> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                entries.Enqueue(new CapturedLog(category, logLevel, exception));
        }
    }

    /// <summary>Stands in for a bug: throws for every call.</summary>
    private sealed class ThrowingClaimDetailsService : IClaimDetailsService
    {
        public const string Message = "Simulated failure with internal detail";

        public Task<ServiceResult<ClaimDetails>> GetClaimDetailsAsync(Guid claimId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(Message);

        public Task<ServiceResult<IReadOnlyList<ClaimHistoryItem>>> GetHistoryAsync(Guid claimId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(Message);
    }
}
