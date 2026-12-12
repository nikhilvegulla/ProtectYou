using System.Collections;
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

    public List<RecordedCommand> RecordedCommands { get; } = [];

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

    protected override DbCommand CreateDbCommand() => new FakeDbCommand(this);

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

public sealed record RecordedParameter(string Name, object? Value, DbType DbType);

public sealed record RecordedCommand(string CommandText, IReadOnlyList<RecordedParameter> Parameters);

internal sealed class FakeDbCommand : DbCommand
{
    private readonly FakeDbConnection _connection;

    public FakeDbCommand(FakeDbConnection connection)
    {
        _connection = connection;
        DbParameterCollection = new FakeDbParameterCollection();
    }

    public override string CommandText { get; set; } = string.Empty;

    public override int CommandTimeout { get; set; }

    public override CommandType CommandType { get; set; }

    public override UpdateRowSource UpdatedRowSource { get; set; }

    protected override DbConnection? DbConnection { get; set; }

    protected override DbParameterCollection DbParameterCollection { get; }

    protected override DbTransaction? DbTransaction { get; set; }

    public override bool DesignTimeVisible { get; set; }

    public override void Cancel()
    {
    }

    public override int ExecuteNonQuery() => Record();

    public override object? ExecuteScalar()
    {
        Record();
        return null;
    }

    public override void Prepare()
    {
    }

    protected override DbParameter CreateDbParameter() => new FakeDbParameter();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        Record();
        return new EmptyDbDataReader();
    }

    private int Record()
    {
        _connection.RecordedCommands.Add(new RecordedCommand(
            CommandText,
            Parameters.Cast<DbParameter>().Select(p => new RecordedParameter(p.ParameterName, p.Value, p.DbType)).ToList()));
        return 0;
    }
}

internal sealed class FakeDbParameter : DbParameter
{
    public override DbType DbType { get; set; }

    public override ParameterDirection Direction { get; set; }

    public override bool IsNullable { get; set; }

    public override string ParameterName { get; set; } = string.Empty;

    public override string SourceColumn { get; set; } = string.Empty;

    public override object? Value { get; set; }

    public override bool SourceColumnNullMapping { get; set; }

    public override int Size { get; set; }

    public override void ResetDbType() => DbType = DbType.Object;
}

internal sealed class FakeDbParameterCollection : DbParameterCollection
{
    private readonly List<FakeDbParameter> _parameters = [];

    public override int Count => _parameters.Count;

    public override bool IsFixedSize => false;

    public override bool IsReadOnly => false;

    public override bool IsSynchronized => false;

    public override object SyncRoot => _parameters;

    public override int Add(object value)
    {
        _parameters.Add((FakeDbParameter)value);
        return _parameters.Count - 1;
    }

    public override void AddRange(Array values)
    {
        foreach (object value in values)
        {
            Add(value);
        }
    }

    public override void Clear() => _parameters.Clear();

    public override bool Contains(object value) => _parameters.Contains((FakeDbParameter)value);

    public override bool Contains(string value) => IndexOf(value) >= 0;

    public override void CopyTo(Array array, int index) => _parameters.ToArray().CopyTo(array, index);

    public override IEnumerator GetEnumerator() => _parameters.GetEnumerator();

    public override int IndexOf(object value) => _parameters.IndexOf((FakeDbParameter)value);

    public override int IndexOf(string parameterName) =>
        _parameters.FindIndex(p => p.ParameterName.Equals(parameterName, StringComparison.OrdinalIgnoreCase));

    public override void Insert(int index, object value) => _parameters.Insert(index, (FakeDbParameter)value);

    public override void Remove(object value) => _parameters.Remove((FakeDbParameter)value);

    public override void RemoveAt(int index) => _parameters.RemoveAt(index);

    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));

    protected override DbParameter GetParameter(int index) => _parameters[index];

    protected override DbParameter GetParameter(string parameterName) => _parameters[IndexOf(parameterName)];

    protected override void SetParameter(int index, DbParameter value) => _parameters[index] = (FakeDbParameter)value;

    protected override void SetParameter(string parameterName, DbParameter value) =>
        _parameters[IndexOf(parameterName)] = (FakeDbParameter)value;
}

internal sealed class EmptyDbDataReader : DbDataReader
{
    public override int Depth => 0;

    public override int FieldCount => 0;

    public override bool HasRows => false;

    public override bool IsClosed => false;

    public override int RecordsAffected => 0;

    public override object this[int ordinal] => throw new NotSupportedException();

    public override object this[string name] => throw new NotSupportedException();

    public override bool GetBoolean(int ordinal) => throw new NotSupportedException();

    public override byte GetByte(int ordinal) => throw new NotSupportedException();

    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) =>
        throw new NotSupportedException();

    public override char GetChar(int ordinal) => throw new NotSupportedException();

    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) =>
        throw new NotSupportedException();

    public override string GetDataTypeName(int ordinal) => throw new NotSupportedException();

    public override DateTime GetDateTime(int ordinal) => throw new NotSupportedException();

    public override decimal GetDecimal(int ordinal) => throw new NotSupportedException();

    public override double GetDouble(int ordinal) => throw new NotSupportedException();

    public override IEnumerator GetEnumerator() => throw new NotSupportedException();

    public override Type GetFieldType(int ordinal) => throw new NotSupportedException();

    public override float GetFloat(int ordinal) => throw new NotSupportedException();

    public override Guid GetGuid(int ordinal) => throw new NotSupportedException();

    public override short GetInt16(int ordinal) => throw new NotSupportedException();

    public override int GetInt32(int ordinal) => throw new NotSupportedException();

    public override long GetInt64(int ordinal) => throw new NotSupportedException();

    public override string GetName(int ordinal) => throw new NotSupportedException();

    public override int GetOrdinal(string name) => throw new NotSupportedException();

    public override string GetString(int ordinal) => throw new NotSupportedException();

    public override object GetValue(int ordinal) => throw new NotSupportedException();

    public override int GetValues(object[] values) => throw new NotSupportedException();

    public override bool IsDBNull(int ordinal) => throw new NotSupportedException();

    public override bool NextResult() => false;

    public override bool Read() => false;
}
