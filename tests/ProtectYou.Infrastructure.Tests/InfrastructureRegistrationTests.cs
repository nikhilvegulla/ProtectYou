using System.Data;
using AutoMapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Extensions;
using ProtectYou.Infrastructure.Repositories;
using ProtectYou.Infrastructure.Tests.Fakes;

namespace ProtectYou.Infrastructure.Tests;

public sealed class InfrastructureRegistrationTests
{
    private const string TestConnectionString =
        "Server=unused;Database=ProtectYou;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void AddInfrastructure_RegistersServicesThatResolveWithScopeValidation()
    {
        using ServiceProvider provider = BuildProvider(TestConnectionString);
        using IServiceScope scope = provider.CreateScope();

        Assert.IsType<SqlConnectionFactory>(scope.ServiceProvider.GetRequiredService<IDbConnectionFactory>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ProtectYouDbContext>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.IsType<UserRepository>(scope.ServiceProvider.GetRequiredService<IUserRepository>());
        Assert.IsType<PolicyRepository>(scope.ServiceProvider.GetRequiredService<IPolicyRepository>());
        Assert.IsType<ClaimRepository>(scope.ServiceProvider.GetRequiredService<IClaimRepository>());
        Assert.IsType<ClaimHistoryRepository>(scope.ServiceProvider.GetRequiredService<IClaimHistoryRepository>());
        Assert.IsType<ClaimPaymentRepository>(scope.ServiceProvider.GetRequiredService<IClaimPaymentRepository>());
        Assert.IsType<DocumentRepository>(scope.ServiceProvider.GetRequiredService<IDocumentRepository>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IMapper>());
    }

    [Fact]
    public void AddInfrastructure_RegistersEachServiceExactlyOnceWithItsLifetime()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = TestConnectionString
            })
            .Build();

        IServiceCollection services = new ServiceCollection().AddInfrastructure(configuration);

        Type[] scopedServices =
        [
            typeof(ProtectYouDbContext),
            typeof(IUnitOfWork),
            typeof(IUserRepository),
            typeof(IPolicyRepository),
            typeof(IClaimRepository),
            typeof(IClaimHistoryRepository),
            typeof(IClaimPaymentRepository),
            typeof(IDocumentRepository)
        ];

        foreach (Type serviceType in scopedServices)
        {
            ServiceDescriptor descriptor = Assert.Single(services, d => d.ServiceType == serviceType);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        }

        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, d => d.ServiceType == typeof(IDbConnectionFactory)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, d => d.ServiceType == typeof(IDocumentStorage)).Lifetime);

        // AutoMapper builds the (expensive) configuration once; IMapper is a cheap transient wrapper over it.
        Assert.Equal(
            ServiceLifetime.Singleton,
            Assert.Single(services, d => d.ServiceType == typeof(AutoMapper.IConfigurationProvider)).Lifetime);
        Assert.Equal(
            ServiceLifetime.Transient,
            Assert.Single(services, d => d.ServiceType == typeof(IMapper)).Lifetime);
    }

    [Fact]
    public void DocumentStorageRoot_UsesTheConfiguredPath_OrADefaultOutsideTheApplication()
    {
        static string Resolve(string? configured) => Extensions.ServiceCollectionExtensions.ResolveDocumentStorageRoot(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["DocumentStorage:RootPath"] = configured })
                .Build());

        string absolute = Path.Combine(Path.GetTempPath(), "protectyou-docs");
        Assert.Equal(absolute, Resolve(absolute));
        Assert.Equal(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "docs")), Resolve("docs"));
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProtectYou", "Documents"),
            Resolve(null));
    }

    [Fact]
    public void AddInfrastructure_UnitOfWorkExposesTheScopeRepositories()
    {
        using ServiceProvider provider = BuildProvider(TestConnectionString);
        using IServiceScope scope = provider.CreateScope();
        IServiceProvider services = scope.ServiceProvider;

        var unitOfWork = services.GetRequiredService<IUnitOfWork>();

        Assert.Same(services.GetRequiredService<IUserRepository>(), unitOfWork.Users);
        Assert.Same(services.GetRequiredService<IPolicyRepository>(), unitOfWork.Policies);
        Assert.Same(services.GetRequiredService<IClaimRepository>(), unitOfWork.Claims);
        Assert.Same(services.GetRequiredService<IClaimHistoryRepository>(), unitOfWork.ClaimHistory);
        Assert.Same(services.GetRequiredService<IClaimPaymentRepository>(), unitOfWork.ClaimPayments);
        Assert.Same(services.GetRequiredService<IDocumentRepository>(), unitOfWork.Documents);
    }

    [Fact]
    public void AddInfrastructure_ContextAndUnitOfWorkAreScoped()
    {
        using ServiceProvider provider = BuildProvider(TestConnectionString);

        using IServiceScope firstScope = provider.CreateScope();
        using IServiceScope secondScope = provider.CreateScope();

        var unitOfWork = firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        Assert.Same(unitOfWork, firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.Same(
            firstScope.ServiceProvider.GetRequiredService<ProtectYouDbContext>(),
            firstScope.ServiceProvider.GetRequiredService<ProtectYouDbContext>());

        Assert.NotSame(unitOfWork, secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>());
        Assert.NotSame(
            firstScope.ServiceProvider.GetRequiredService<ProtectYouDbContext>(),
            secondScope.ServiceProvider.GetRequiredService<ProtectYouDbContext>());
    }

    [Fact]
    public async Task UnitOfWorkTransaction_IsVisibleOnScopeContext_AndScopeDisposalReleasesConnection()
    {
        var connectionFactory = new FakeConnectionFactory();
        await using ServiceProvider provider = BuildProvider(TestConnectionString, connectionFactory);
        ProtectYouDbContext dbContext;

        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            dbContext = scope.ServiceProvider.GetRequiredService<ProtectYouDbContext>();

            await unitOfWork.BeginTransactionAsync();

            Assert.True(dbContext.HasActiveTransaction);
            Assert.Same(Assert.Single(connectionFactory.CreatedConnections).Transactions[0], dbContext.Transaction);
        }

        FakeDbConnection connection = Assert.Single(connectionFactory.CreatedConnections);
        Assert.True(connection.IsDisposed);
        Assert.True(connection.Transactions[0].IsDisposed);
        Assert.False(connection.Transactions[0].IsCommitted);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => dbContext.GetOpenConnectionAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddInfrastructure_WithoutConnectionString_ThrowsNamingTheMissingSetting(string? connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => BuildProvider(connectionString));

        Assert.Contains("DefaultConnection", exception.Message);
    }

    [Fact]
    public void SqlConnectionFactory_CreatesNewUnopenedConnectionOnEachCall()
    {
        var factory = new SqlConnectionFactory(TestConnectionString);

        using var first = factory.CreateConnection();
        using var second = factory.CreateConnection();

        Assert.IsType<SqlConnection>(first);
        Assert.NotSame(first, second);
        Assert.Equal(ConnectionState.Closed, first.State);
    }

    private static ServiceProvider BuildProvider(
        string? connectionString,
        IDbConnectionFactory? connectionFactoryOverride = null)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString
            })
            .Build();

        // AutoMapper 15 resolves ILoggerFactory from DI; the ASP.NET Core host registers one.
        IServiceCollection services = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddInfrastructure(configuration);

        if (connectionFactoryOverride is not null)
        {
            services.AddSingleton(connectionFactoryOverride);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
