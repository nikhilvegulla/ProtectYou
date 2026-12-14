using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Extensions;
using ProtectYou.Application.Interfaces.Services;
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
            ServiceLifetime.Scoped,
            Assert.Single(services, d => d.ServiceType == typeof(IClaimDetailsService)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Scoped,
            Assert.Single(services, d => d.ServiceType == typeof(IClaimStatusService)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, d => d.ServiceType == typeof(ClaimListQueryValidator)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, d => d.ServiceType == typeof(UpdateClaimStatusRequestValidator)).Lifetime);

        foreach (Type service in new[] { typeof(IClaimFinancialService), typeof(IClaimPaymentService), typeof(IClaimDocumentService) })
        {
            Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == service).Lifetime);
        }

        foreach (Type validator in new[]
                 {
                     typeof(UpdateFinancialAssessmentRequestValidator),
                     typeof(ApproveClaimRequestValidator),
                     typeof(RecordPaymentRequestValidator),
                     typeof(UpdatePaymentStatusRequestValidator),
                     typeof(UploadDocumentRequestValidator)
                 })
        {
            Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == validator).Lifetime);
        }
    }

    // Resolving the services with their real dependencies (unit of work, repositories, user context)
    // is covered by ProtectYou.API.Tests, which host the real API against a LocalDB test database:
    // every request builds one of the claim controllers, which together depend on all the claim services.
}
