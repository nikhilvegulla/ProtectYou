using System.Data;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Tests.Fakes;

namespace ProtectYou.Infrastructure.Tests;

public sealed class ProtectYouDbContextTests : IAsyncLifetime
{
    private readonly FakeConnectionFactory _connectionFactory = new();
    private readonly ProtectYouDbContext _dbContext;

    public ProtectYouDbContextTests()
    {
        _dbContext = new ProtectYouDbContext(_connectionFactory);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public void Constructor_DoesNotCreateConnection()
    {
        Assert.Empty(_connectionFactory.CreatedConnections);
        Assert.False(_dbContext.HasActiveTransaction);
    }

    [Fact]
    public async Task GetOpenConnectionAsync_CreatesAndOpensConnectionOnFirstUse()
    {
        var connection = await _dbContext.GetOpenConnectionAsync();

        Assert.Same(Assert.Single(_connectionFactory.CreatedConnections), connection);
        Assert.Equal(ConnectionState.Open, connection.State);
    }

    [Fact]
    public async Task GetOpenConnectionAsync_CalledRepeatedly_ReusesOneOpenConnection()
    {
        var first = await _dbContext.GetOpenConnectionAsync();
        var second = await _dbContext.GetOpenConnectionAsync();

        Assert.Same(first, second);
        FakeDbConnection connection = Assert.Single(_connectionFactory.CreatedConnections);
        Assert.Equal(1, connection.OpenCount);
    }

    [Fact]
    public async Task GetOpenConnectionAsync_AfterConnectionLossWithoutTransaction_ReopensSameConnection()
    {
        var connection = (FakeDbConnection)await _dbContext.GetOpenConnectionAsync();
        connection.SimulateConnectionLoss();

        var reopened = await _dbContext.GetOpenConnectionAsync();

        Assert.Same(connection, reopened);
        Assert.Equal(ConnectionState.Open, reopened.State);
        Assert.Equal(2, connection.OpenCount);
    }

    [Fact]
    public async Task GetOpenConnectionAsync_AfterConnectionLossDuringTransaction_Throws()
    {
        await _dbContext.BeginTransactionAsync();
        Assert.Single(_connectionFactory.CreatedConnections).SimulateConnectionLoss();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _dbContext.GetOpenConnectionAsync());
    }

    [Fact]
    public async Task BeginTransactionAsync_StartsTransactionOnScopeConnection()
    {
        await _dbContext.BeginTransactionAsync();

        FakeDbConnection connection = Assert.Single(_connectionFactory.CreatedConnections);
        Assert.Same(Assert.Single(connection.Transactions), _dbContext.Transaction);
        Assert.Same(connection, _dbContext.Transaction!.Connection);
        Assert.True(_dbContext.HasActiveTransaction);
    }

    [Fact]
    public async Task BeginTransactionAsync_WhenTransactionActive_ThrowsAndKeepsExistingTransaction()
    {
        await _dbContext.BeginTransactionAsync();
        var existing = _dbContext.Transaction;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _dbContext.BeginTransactionAsync());

        Assert.Same(existing, _dbContext.Transaction);
    }

    [Fact]
    public async Task CommitTransactionAsync_CommitsAndEndsTransaction()
    {
        await _dbContext.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;

        await _dbContext.CommitTransactionAsync();

        Assert.True(transaction.IsCommitted);
        Assert.True(transaction.IsDisposed);
        Assert.False(_dbContext.HasActiveTransaction);
    }

    [Fact]
    public async Task CommitTransactionAsync_WhenCommitFails_RethrowsAndLeavesNoActiveTransaction()
    {
        _connectionFactory.FailOnCommit = true;
        await _dbContext.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _dbContext.CommitTransactionAsync());

        Assert.False(transaction.IsCommitted);
        Assert.True(transaction.IsDisposed);
        Assert.False(_dbContext.HasActiveTransaction);
    }

    [Fact]
    public async Task RollbackTransactionAsync_RollsBackAndEndsTransaction()
    {
        await _dbContext.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;

        await _dbContext.RollbackTransactionAsync();

        Assert.True(transaction.IsRolledBack);
        Assert.True(transaction.IsDisposed);
        Assert.False(_dbContext.HasActiveTransaction);
    }

    [Fact]
    public async Task CommitAndRollback_WithoutActiveTransaction_Throw()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _dbContext.CommitTransactionAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => _dbContext.RollbackTransactionAsync());
    }

    [Fact]
    public async Task BeginTransactionAsync_AfterCommit_StartsNewTransactionOnSameConnection()
    {
        await _dbContext.BeginTransactionAsync();
        await _dbContext.CommitTransactionAsync();

        await _dbContext.BeginTransactionAsync();

        FakeDbConnection connection = Assert.Single(_connectionFactory.CreatedConnections);
        Assert.Equal(2, connection.Transactions.Count);
        Assert.Same(connection.Transactions[1], _dbContext.Transaction);
    }

    [Fact]
    public async Task DisposeAsync_WithUncommittedTransaction_DisposesTransactionAndConnection()
    {
        await _dbContext.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;
        FakeDbConnection connection = Assert.Single(_connectionFactory.CreatedConnections);

        await _dbContext.DisposeAsync();

        Assert.False(transaction.IsCommitted);
        Assert.True(transaction.IsDisposed);
        Assert.True(connection.IsDisposed);
        Assert.False(_dbContext.HasActiveTransaction);
    }

    [Fact]
    public async Task Dispose_DisposesTransactionAndConnection()
    {
        await _dbContext.BeginTransactionAsync();
        var transaction = (FakeDbTransaction)_dbContext.Transaction!;
        FakeDbConnection connection = Assert.Single(_connectionFactory.CreatedConnections);

        _dbContext.Dispose();

        Assert.True(transaction.IsDisposed);
        Assert.True(connection.IsDisposed);
    }

    [Fact]
    public async Task Dispose_CalledRepeatedlyOrWithoutConnection_DoesNotThrow()
    {
        await _dbContext.DisposeAsync();
        await _dbContext.DisposeAsync();
        _dbContext.Dispose();

        Assert.Empty(_connectionFactory.CreatedConnections);
    }

    [Fact]
    public async Task AllOperations_AfterDispose_ThrowObjectDisposedException()
    {
        await _dbContext.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => _dbContext.GetOpenConnectionAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _dbContext.BeginTransactionAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _dbContext.CommitTransactionAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => _dbContext.RollbackTransactionAsync());
    }
}
