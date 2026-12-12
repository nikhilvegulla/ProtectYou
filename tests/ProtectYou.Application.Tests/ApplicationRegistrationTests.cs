using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Extensions;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Application.Services;
using ProtectYou.Application.Tests.Fakes;
using ProtectYou.Application.Validators;

namespace ProtectYou.Application.Tests;

public sealed class ApplicationRegistrationTests
{
    [Fact]
    public void AddApplication_RegistersServicesWithTheirLifetimes()
    {
        IServiceCollection services = new ServiceCollection().AddApplication();

        Assert.Equal(
            ServiceLifetime.Scoped,
            Assert.Single(services, d => d.ServiceType == typeof(IClaimService)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, d => d.ServiceType == typeof(ClaimListQueryValidator)).Lifetime);
    }

    [Fact]
    public void AddApplication_ResolvesClaimService_WhenARepositoryIsRegistered()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddApplication()
            .AddScoped<IClaimRepository, FakeClaimRepository>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using IServiceScope scope = provider.CreateScope();

        Assert.IsType<ClaimService>(scope.ServiceProvider.GetRequiredService<IClaimService>());
    }
}
