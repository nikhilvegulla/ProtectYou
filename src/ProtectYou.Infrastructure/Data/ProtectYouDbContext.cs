using System.Data;
using System.Data.Common;
using Dapper;

namespace ProtectYou.Infrastructure.Data;

/// <summary>
/// Lightweight database context for one DI scope: owns a single lazily opened connection and
/// at most one transaction. Repositories read <see cref="GetOpenConnectionAsync"/> and
/// <see cref="Transaction"/> from the scope's instance, so their commands always run on the
/// active transaction. There is no change tracking; every write is an explicit Dapper command.
/// </summary>
public sealed class ProtectYouDbContext : IDisposable, IAsyncDisposable
{
    private readonly IDbConnectionFactory _connectionFactory;
    private DbConnection? _connection;
    private bool _disposed;

    public ProtectYouDbContext(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    /// <summary>The active transaction, or <c>null</c> when commands run outside a transaction.</summary>
    public DbTransaction? Transaction { get; private set; }

    public bool HasActiveTransaction => Transaction is not null;

    /// <summary>
    /// Returns the scope's connection, creating and opening it on first use.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The connection was lost while a transaction was active. Reopening would silently run
    /// later commands outside that transaction, so the caller must abandon the operation.
    /// </exception>
    public async Task<DbConnection> GetOpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _connection ??= _connectionFactory.CreateConnection();

        if (_connection.State == ConnectionState.Open)
        {
            return _connection;
        }

        if (HasActiveTransaction)
        {
            throw new InvalidOperationException(
                "The database connection was lost while a transaction was active.");
        }

        if (_connection.State == ConnectionState.Broken)
        {
            await _connection.CloseAsync();
        }

        await _connection.OpenAsync(cancellationToken);
        return _connection;
    }

    /// <summary>
    /// Builds a Dapper command bound to the active transaction (if any). Repositories must use this
    /// for every command so their work joins the current unit of work.
    /// </summary>
    public CommandDefinition CreateCommand(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default) =>
        new(sql, parameters, Transaction, cancellationToken: cancellationToken);

    /// <exception cref="InvalidOperationException">A transaction is already active.</exception>
    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (HasActiveTransaction)
        {
            throw new InvalidOperationException("A transaction is already active. Nested transactions are not supported.");
        }

        DbConnection connection = await GetOpenConnectionAsync(cancellationToken);
        Transaction = await connection.BeginTransactionAsync(cancellationToken);
    }

    /// <summary>Commits the active transaction. The transaction is ended even if the commit fails.</summary>
    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        DbTransaction transaction = GetActiveTransaction("commit");

        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await EndTransactionAsync(transaction);
        }
    }

    /// <summary>Rolls back the active transaction. The transaction is ended even if the rollback fails.</summary>
    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        DbTransaction transaction = GetActiveTransaction("roll back");

        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        finally
        {
            await EndTransactionAsync(transaction);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Transaction?.Dispose();
        Transaction = null;
        _connection?.Dispose();
        _connection = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (Transaction is not null)
        {
            await Transaction.DisposeAsync();
            Transaction = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    private DbTransaction GetActiveTransaction(string operation)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return Transaction
            ?? throw new InvalidOperationException($"There is no active transaction to {operation}.");
    }

    private async Task EndTransactionAsync(DbTransaction transaction)
    {
        Transaction = null;
        await transaction.DisposeAsync();
    }
}
