using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProtectYou.API.Tests;

/// <summary>
/// Hosts the real API (routing, model binding, validation, JSON, services, repositories) against a
/// throwaway SQL Server database created by <c>SqlServerDatabaseFixture</c>. The ProtectYou database
/// is never used.
/// </summary>
public sealed class ClaimsApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly Guid? _currentUserId;

    /// <param name="currentUserId">The acting adjuster (<c>DevelopmentUser:UserId</c>) for endpoints that change a claim.</param>
    public ClaimsApiFactory(string connectionString, Guid? currentUserId = null)
    {
        _connectionString = connectionString;
        _currentUserId = currentUserId;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);

        if (_currentUserId is { } userId)
        {
            builder.UseSetting("DevelopmentUser:UserId", userId.ToString());
        }
    }
}
