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

    /// <summary>
    /// A temporary document storage directory for this host, so tests never write to the default location.
    /// It is deleted when the factory is disposed.
    /// </summary>
    public string DocumentStorageRoot { get; } =
        Path.Combine(Path.GetTempPath(), "ProtectYou.ApiTests", Guid.NewGuid().ToString("N"));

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
        builder.UseSetting("DocumentStorage:RootPath", DocumentStorageRoot);

        if (_currentUserId is { } userId)
        {
            builder.UseSetting("DevelopmentUser:UserId", userId.ToString());
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        if (Directory.Exists(DocumentStorageRoot))
        {
            Directory.Delete(DocumentStorageRoot, recursive: true);
        }
    }
}
