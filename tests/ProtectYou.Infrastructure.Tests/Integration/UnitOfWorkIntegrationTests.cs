using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>
/// Resolves the unit of work from the real DI registration and checks, against SQL Server, that
/// all repositories in a scope write through one shared transaction.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class UnitOfWorkIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerDatabaseFixture _database;
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;
    private readonly IUnitOfWork _unitOfWork;
    private ClaimParties _parties = null!;

    public UnitOfWorkIntegrationTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _provider = database.CreateServiceProvider();
        _scope = _provider.CreateAsyncScope();
        _unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
    }

    public async Task InitializeAsync() => _parties = await ClaimParties.CreateAsync(_database);

    public async Task DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    [Fact]
    public async Task Commit_PersistsClaimUpdateAndHistoryTogether()
    {
        Claim claim = _parties.NewClaim();
        await _unitOfWork.Claims.CreateAsync(claim);

        await _unitOfWork.BeginTransactionAsync();
        claim.Status = ClaimStatus.UnderReview;
        Assert.True(await _unitOfWork.Claims.UpdateAsync(claim));
        await _unitOfWork.ClaimHistory.CreateAsync(
            _parties.NewStatusHistory(claim.ClaimId, ClaimStatus.Submitted, ClaimStatus.UnderReview));
        await _unitOfWork.CommitAsync();

        Assert.False(_unitOfWork.HasActiveTransaction);
        Assert.Equal(
            [(short)ClaimStatus.UnderReview],
            await _database.QueryAsync<short>("SELECT Status FROM dbo.Claim WHERE ClaimId = @ClaimId;", new { claim.ClaimId }));
        Assert.Equal(1, await CountAsync("dbo.ClaimHistory", claim.ClaimId));
    }

    [Fact]
    public async Task Rollback_DiscardsEveryRepositoryWriteInTheTransaction()
    {
        await _unitOfWork.BeginTransactionAsync();

        Claim claim = _parties.NewClaim(approvedAmount: 1_000m);
        await _unitOfWork.Claims.CreateAsync(claim);
        await _unitOfWork.ClaimHistory.CreateAsync(
            _parties.NewStatusHistory(claim.ClaimId, ClaimStatus.Submitted, ClaimStatus.UnderReview));
        await _unitOfWork.ClaimPayments.CreateAsync(new ClaimPayment
        {
            ClaimId = claim.ClaimId,
            Amount = 400m,
            PaymentStatus = PaymentStatus.Completed
        });
        await _unitOfWork.Documents.CreateAsync(_parties.NewDocument(claim.ClaimId));

        Assert.NotNull(await _unitOfWork.Claims.GetByIdAsync(claim.ClaimId));
        Assert.Equal(400m, await _unitOfWork.ClaimPayments.GetCompletedAmountByClaimIdAsync(claim.ClaimId));

        await _unitOfWork.RollbackAsync();

        Assert.Equal(0, await CountAsync("dbo.Claim", claim.ClaimId));
        Assert.Equal(0, await CountAsync("dbo.ClaimHistory", claim.ClaimId));
        Assert.Equal(0, await CountAsync("dbo.ClaimPayment", claim.ClaimId));
        Assert.Equal(0, await CountAsync("dbo.Document", claim.ClaimId));
        Assert.Null(await _unitOfWork.Claims.GetByIdAsync(claim.ClaimId));
    }

    [Fact]
    public async Task FailureMidTransaction_RollsBackEarlierWrites()
    {
        Claim claim = _parties.NewClaim();

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            await _unitOfWork.Claims.CreateAsync(claim);
            await _unitOfWork.ClaimPayments.CreateAsync(new ClaimPayment
            {
                ClaimId = claim.ClaimId,
                Amount = 0m,
                PaymentStatus = PaymentStatus.Pending
            });
            await _unitOfWork.CommitAsync();
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            await _unitOfWork.RollbackAsync();
        }

        Assert.False(_unitOfWork.HasActiveTransaction);
        Assert.Equal(0, await CountAsync("dbo.Claim", claim.ClaimId));
    }

    [Fact]
    public async Task RepositoriesInScope_ShareOneConnectionAndTheActiveTransaction()
    {
        var dbContext = _scope.ServiceProvider.GetRequiredService<ProtectYouDbContext>();

        await _unitOfWork.BeginTransactionAsync();

        // The document's foreign key check reads the uncommitted claim, which only succeeds
        // (rather than blocking) when both inserts run in the same transaction.
        Claim claim = _parties.NewClaim();
        await _unitOfWork.Claims.CreateAsync(claim);
        await _unitOfWork.Documents.CreateAsync(_parties.NewDocument(claim.ClaimId));

        DbConnection connection = await dbContext.GetOpenConnectionAsync();
        Assert.NotNull(dbContext.Transaction);
        Assert.Same(connection, dbContext.Transaction.Connection);
        Assert.Equal(1, await dbContext.ExecuteScalarAsync<int>("SELECT @@TRANCOUNT;"));

        await _unitOfWork.RollbackAsync();

        Assert.Equal(0, await dbContext.ExecuteScalarAsync<int>("SELECT @@TRANCOUNT;"));
        Assert.Same(connection, await dbContext.GetOpenConnectionAsync());
        Assert.Equal(0, await CountAsync("dbo.Document", claim.ClaimId));
    }

    private async Task<int> CountAsync(string table, Guid claimId) =>
        (await _database.QueryAsync<int>($"SELECT COUNT(*) FROM {table} WHERE ClaimId = @ClaimId;", new { ClaimId = claimId }))[0];
}
