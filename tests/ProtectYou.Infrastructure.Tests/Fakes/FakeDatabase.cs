using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Tests.Fakes;

/// <summary>
/// In-memory stand-ins for ADO.NET connections and transactions, so connection and transaction
/// handling can be verified without a real SQL Server.
/// </summary>
public sealed class FakeConnectionFactory : IDbConnectionFactory
{
    public List<FakeDbConnection> CreatedConnections { get; } = [];

    public bool FailOnCommit { get; set; }

    public DbConnection CreateConnection()
    {
        var connection = new FakeDbConnection(FailOnCommit);
        CreatedConnections.Add(connection);
        return connection;
    }
}

public sealed class FakeDbConnection : DbConnection
{
    private readonly bool _failOnCommit;
    private ConnectionState _state = ConnectionState.Closed;

    public FakeDbConnection(bool failOnCommit)
    {
        _failOnCommit = failOnCommit;
    }

    public List<FakeDbTransaction> Transactions { get; } = [];

    public int OpenCount { get; private set; }

    public bool IsDisposed { get; private set; }

    [AllowNull]
    public override string ConnectionString { get; set; } = "Fake";

    public override string Database => "Fake";

    public override string DataSource => "Fake";

    public override string ServerVersion => "1.0";

    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

    public override void Open()
    {
        _state = ConnectionState.Open;
        OpenCount++;
    }

    public override void Close() => _state = ConnectionState.Closed;

    public void SimulateConnectionLoss() => _state = ConnectionState.Broken;

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        var transaction = new FakeDbTransaction(this, isolationLevel, _failOnCommit);
        Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand() =>
        throw new NotSupportedException("Commands are not supported by the fake.");

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        _state = ConnectionState.Closed;
        base.Dispose(disposing);
    }
}

public sealed class FakeDbTransaction : DbTransaction
{
    private readonly FakeDbConnection _connection;
    private readonly bool _failOnCommit;

    public FakeDbTransaction(FakeDbConnection connection, IsolationLevel isolationLevel, bool failOnCommit)
    {
        _connection = connection;
        _failOnCommit = failOnCommit;
        IsolationLevel = isolationLevel;
    }

    public bool IsCommitted { get; private set; }

    public bool IsRolledBack { get; private set; }

    public bool IsDisposed { get; private set; }

    public override IsolationLevel IsolationLevel { get; }

    protected override DbConnection DbConnection => _connection;

    public override void Commit()
    {
        EnsureNotCompleted();

        if (_failOnCommit)
        {
            throw new InvalidOperationException("Simulated commit failure.");
        }

        IsCommitted = true;
    }

    public override void Rollback()
    {
        EnsureNotCompleted();
        IsRolledBack = true;
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }

    private void EnsureNotCompleted()
    {
        if (IsCommitted || IsRolledBack || IsDisposed)
        {
            throw new InvalidOperationException("The transaction has already completed.");
        }
    }
}
