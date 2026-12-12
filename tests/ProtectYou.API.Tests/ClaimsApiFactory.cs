using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProtectYou.Application.Interfaces.Repositories;

namespace ProtectYou.API.Tests;

/// <summary>
/// Hosts the real API pipeline (routing, model binding, validation, JSON) with the claim repository
/// replaced by <see cref="RecordingClaimRepository"/>, so no database is needed.
/// </summary>
public sealed class ClaimsApiFactory : WebApplicationFactory<Program>
{
    public RecordingClaimRepository ClaimRepository { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused;Database=unused;");
        builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton<IClaimRepository>(ClaimRepository)));
    }
}
