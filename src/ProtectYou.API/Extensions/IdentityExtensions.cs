using ProtectYou.API.Identity;
using ProtectYou.Application.Interfaces;

namespace ProtectYou.API.Extensions;

public static class IdentityExtensions
{
    /// <summary>
    /// Registers the development user context (<see cref="DevelopmentUserContext"/>), bound to the
    /// <c>DevelopmentUser</c> configuration section. Scoped: one instance per request.
    /// </summary>
    public static IServiceCollection AddDevelopmentUserContext(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DevelopmentUserOptions>(configuration.GetSection(DevelopmentUserOptions.SectionName));
        services.AddHttpContextAccessor();
        services.AddScoped<IUserContext, DevelopmentUserContext>();

        return services;
    }
}
