using AutoMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Mapping;
using ProtectYou.Infrastructure.Repositories;

namespace ProtectYou.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    private const string ConnectionStringName = "DefaultConnection";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString(ConnectionStringName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. " +
                $"Set ConnectionStrings:{ConnectionStringName} in appsettings or the " +
                $"ConnectionStrings__{ConnectionStringName} environment variable.");
        }

        // Stateless: holds only the connection string and creates a new connection per call.
        services.AddSingleton<IDbConnectionFactory>(new SqlConnectionFactory(connectionString));

        // The mapping configuration is a singleton; IMapper is a transient wrapper over it.
        // AutoMapper 15 resolves ILoggerFactory from DI (the ASP.NET Core host provides it).
        // A second call is ignored once IMapper is registered.
        services.AddAutoMapper(_ => { }, typeof(DatabaseMappingProfile));

        // Scoped so every repository and the unit of work in a request share one context,
        // and therefore one connection and transaction.
        services.AddScoped<ProtectYouDbContext>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPolicyRepository, PolicyRepository>();
        services.AddScoped<IClaimRepository, ClaimRepository>();
        services.AddScoped<IClaimHistoryRepository, ClaimHistoryRepository>();
        services.AddScoped<IClaimPaymentRepository, ClaimPaymentRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork.UnitOfWork>();

        return services;
    }
}
