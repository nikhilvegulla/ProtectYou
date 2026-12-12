using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Services;
using ProtectYou.Application.Validators;

namespace ProtectYou.Application.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers application services. Repositories are registered by the Infrastructure layer.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<ClaimListQueryValidator>();
        services.AddScoped<IClaimService, ClaimService>();

        return services;
    }
}
