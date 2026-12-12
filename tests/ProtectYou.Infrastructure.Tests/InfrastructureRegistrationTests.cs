using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Extensions;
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

        IServiceCollection services = new ServiceCollection().AddInfrastructure(configuration);

        if (connectionFactoryOverride is not null)
        {
            services.AddSingleton(connectionFactoryOverride);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
