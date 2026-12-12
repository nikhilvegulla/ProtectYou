using ProtectYou.Application.Interfaces;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Repositories;
using ProtectYou.Infrastructure.Tests.Fakes;

namespace ProtectYou.Infrastructure.Tests;

public sealed class UnitOfWorkTests : IAsyncLifetime
{
    private readonly FakeConnectionFactory _connectionFactory = new();
    private readonly ProtectYouDbContext _dbContext;
    private readonly IUnitOfWork _unitOfWork;

    public UnitOfWorkTests()
    {
        _dbContext = new ProtectYouDbContext(_connectionFactory);
        _unitOfWork = new UnitOfWork.UnitOfWork(
            _dbContext,
            new UserRepository(_dbContext, TestMappers.Mapper),
            new PolicyRepository(_dbContext, TestMappers.Mapper),
            new ClaimRepository(_dbContext, TestMappers.Mapper),
            new ClaimHistoryRepository(_dbContext, TestMappers.Mapper),
            new ClaimPaymentRepository(_dbContext, TestMappers.Mapper),
            new DocumentRepository(_dbContext, TestMappers.Mapper));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task BeginTransactionAsync_OpensOneConnectionAndStartsTransactionOnContext()
    {
        await _unitOfWork.BeginTransactionAsync();

        FakeDbConnection connection = Assert.Single(_connectionFactory.CreatedConnections);
        Assert.Equal(1, connection.OpenCount);
        FakeDbTransaction transaction = Assert.Single(connection.Transactions);
        Assert.Same(transaction, _dbContext.Transaction);
        Assert.True(_unitOfWork.HasActiveTransaction);
    }

    [Fact]
    public async Task CommitAsync_CommitsDisposesAndClearsTransaction()
    {
        await _unitOfWork.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;

        await _unitOfWork.CommitAsync();

        Assert.True(transaction.IsCommitted);
        Assert.False(transaction.IsRolledBack);
        Assert.True(transaction.IsDisposed);
        Assert.False(_unitOfWork.HasActiveTransaction);
    }

    [Fact]
    public async Task RollbackAsync_RollsBackDisposesAndClearsTransaction()
    {
        await _unitOfWork.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;

        await _unitOfWork.RollbackAsync();

        Assert.True(transaction.IsRolledBack);
        Assert.False(transaction.IsCommitted);
        Assert.True(transaction.IsDisposed);
        Assert.False(_unitOfWork.HasActiveTransaction);
    }

    [Fact]
    public async Task BeginTransactionAsync_WhenTransactionAlreadyActive_Throws()
    {
        await _unitOfWork.BeginTransactionAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _unitOfWork.BeginTransactionAsync());
    }

    [Fact]
    public async Task CommitAsync_WithoutActiveTransaction_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _unitOfWork.CommitAsync());
    }

    [Fact]
    public async Task RollbackAsync_WithoutActiveTransaction_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _unitOfWork.RollbackAsync());
    }

    [Fact]
    public async Task CommitAsync_AfterCommit_Throws()
    {
        await _unitOfWork.BeginTransactionAsync();
        await _unitOfWork.CommitAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _unitOfWork.CommitAsync());
    }
}
