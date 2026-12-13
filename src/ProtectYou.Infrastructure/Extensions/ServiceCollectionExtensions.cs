using AutoMapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Mapping;
using ProtectYou.Infrastructure.Repositories;
using ProtectYou.Infrastructure.Storage;

namespace ProtectYou.Infrastructure.Extensions;

public static class ServiceCollectionExtensions
{
    private const string ConnectionStringName = "DefaultConnection";

    /// <summary>Configuration key for the document storage directory.</summary>
    public const string DocumentStorageRootPathKey = "DocumentStorage:RootPath";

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

        // Stateless apart from its root directory, so one instance serves every request.
        services.AddSingleton<IDocumentStorage>(new LocalDocumentStorage(ResolveDocumentStorageRoot(configuration)));

        return services;
    }

    /// <summary>
    /// The configured <c>DocumentStorage:RootPath</c>; a relative path is resolved against the application's base
    /// directory. When it is not set, files go to <c>%LOCALAPPDATA%/ProtectYou/Documents</c>, which is outside the
    /// repository and anything the API serves.
    /// </summary>
    public static string ResolveDocumentStorageRoot(IConfiguration configuration)
    {
        string? configured = configuration[DocumentStorageRootPathKey];

        if (string.IsNullOrWhiteSpace(configured))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProtectYou", "Documents");
        }

        return Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configured));
    }
}
