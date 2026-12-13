using Dapper;
using Microsoft.Data.SqlClient;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>
/// <see cref="DatabaseError"/> against real SQL Server errors (a <see cref="SqlException"/> cannot be
/// constructed in a unit test): each failure is provoked on the throwaway test database.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class DatabaseErrorTests
{
    private readonly SqlServerDatabaseFixture _database;

    public DatabaseErrorTests(SqlServerDatabaseFixture database)
    {
        _database = database;
    }

    [Fact]
    public async Task DuplicatePrimaryKey_IsAUniqueKeyViolation()
    {
        SqlException exception = await CaptureAsync(_database.ConnectionString,
            "CREATE TABLE #Keys (Id INT PRIMARY KEY); INSERT INTO #Keys VALUES (1); INSERT INTO #Keys VALUES (1);");

        Assert.Equal(2627, exception.Number);
        Assert.Equal(DatabaseErrorKind.UniqueKeyViolation, DatabaseError.Classify(exception));
    }

    [Fact]
    public async Task CommandTimeout_IsTransient()
    {
        SqlException exception = await CaptureAsync(_database.ConnectionString, "WAITFOR DELAY '00:00:05';", commandTimeout: 1);

        Assert.Equal(-2, exception.Number);
        Assert.Equal(DatabaseErrorKind.Transient, DatabaseError.Classify(exception));
    }

    [Fact]
    public async Task MissingDatabase_IsUnavailable()
    {
        string missing = new SqlConnectionStringBuilder(_database.ConnectionString)
        {
            InitialCatalog = $"ProtectYou_Missing_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;

        SqlException exception = await CaptureAsync(missing, "SELECT 1;");

        Assert.Equal(4060, exception.Number);
        Assert.Equal(DatabaseErrorKind.Unavailable, DatabaseError.Classify(exception));
    }

    [Fact]
    public async Task OtherSqlErrors_AreNotClassified()
    {
        SqlException exception = await CaptureAsync(_database.ConnectionString, "SELECT 1 / 0;");

        Assert.Equal(8134, exception.Number);
        Assert.Equal(DatabaseErrorKind.None, DatabaseError.Classify(exception));
    }

    [Fact]
    public async Task WrappedSqlException_IsFoundInTheInnerExceptionChain()
    {
        SqlException exception = await CaptureAsync(_database.ConnectionString,
            "CREATE TABLE #Keys (Id INT PRIMARY KEY); INSERT INTO #Keys VALUES (1), (1);");

        Assert.Equal(
            DatabaseErrorKind.UniqueKeyViolation,
            DatabaseError.Classify(new InvalidOperationException("wrapper", exception)));
    }

    [Fact]
    public void NonDatabaseException_IsNotClassified()
    {
        Assert.Equal(DatabaseErrorKind.None, DatabaseError.Classify(new InvalidOperationException("not a database error")));
    }

    private static async Task<SqlException> CaptureAsync(string connectionString, string sql, int? commandTimeout = null) =>
        await Assert.ThrowsAsync<SqlException>(async () =>
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await connection.ExecuteAsync(sql, commandTimeout: commandTimeout);
        });
}
