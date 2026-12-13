using Dapper;
using Microsoft.Data.SqlClient;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Repositories;

namespace ProtectYou.Infrastructure.Tests.Integration;

[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class DatabaseSchemaTests
{
    private const int CheckOrForeignKeyViolation = 547;
    private const int UniqueConstraintViolation = 2627;

    private readonly SqlServerDatabaseFixture _database;

    public DatabaseSchemaTests(SqlServerDatabaseFixture database)
    {
        _database = database;
    }

    [Fact]
    public void Scripts_RunInDependencyOrder()
    {
        Assert.Equal(
            [
                "001_Create_User.sql",
                "002_Create_Policy.sql",
                "003_Create_Claim.sql",
                "004_Create_ClaimHistory.sql",
                "005_Create_ClaimPayment.sql",
                "006_Create_Document.sql",
                "007_Add_ClaimHistory_Reason.sql",
                "008_Create_ClaimPaymentIdempotency.sql",
                "009_Add_ClaimHistory_PaymentStatus.sql",
                "010_Enable_Snapshot_Isolation.sql"
            ],
            SqlServerDatabaseFixture.ScriptPaths.Select(Path.GetFileName));
    }

    [Fact]
    public async Task Database_ContainsExactlyTheSevenTables()
    {
        IReadOnlyList<string> tables = await _database.QueryAsync<string>(
            "SELECT name FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo') ORDER BY name;");

        Assert.Equal(["Claim", "ClaimHistory", "ClaimPayment", "ClaimPaymentIdempotency", "Document", "Policy", "User"], tables);
    }

    [Fact]
    public async Task SnapshotIsolation_IsAllowed()
    {
        Assert.Equal(
            "ON",
            Assert.Single(await _database.QueryAsync<string>(
                "SELECT snapshot_isolation_state_desc FROM sys.databases WHERE database_id = DB_ID();")));
    }

    [Fact]
    public async Task PrimaryAndUniqueKeys_MatchTheDesign()
    {
        IReadOnlyList<string> keys = await _database.QueryAsync<string>(
            """
            SELECT OBJECT_NAME(kc.parent_object_id) + N'.' + kc.name + N'(' + c.name + N')'
            FROM sys.key_constraints kc
            JOIN sys.index_columns ic ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
            JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            ORDER BY 1;
            """);

        Assert.Equal(
            [
                "Claim.PK_Claim(ClaimId)",
                "Claim.UQ_Claim_ClaimNumber(ClaimNumber)",
                "ClaimHistory.PK_ClaimHistory(ClaimHistoryId)",
                "ClaimPayment.PK_ClaimPayment(PaymentId)",
                "ClaimPaymentIdempotency.PK_ClaimPaymentIdempotency(ClaimId)",
                "ClaimPaymentIdempotency.PK_ClaimPaymentIdempotency(IdempotencyKey)",
                "ClaimPaymentIdempotency.UQ_ClaimPaymentIdempotency_PaymentId(PaymentId)",
                "Document.PK_Document(DocumentId)",
                "Policy.PK_Policy(PolicyId)",
                "Policy.UQ_Policy_PolicyNumber(PolicyNumber)",
                "User.PK_User(UserId)",
                "User.UQ_User_Email(Email)"
            ],
            keys);
    }

    [Fact]
    public async Task ForeignKeys_MatchTheDesign()
    {
        IReadOnlyList<string> foreignKeys = await _database.QueryAsync<string>(
            """
            SELECT fk.name + N': ' + OBJECT_NAME(fk.parent_object_id) + N'.' + pc.name
                   + N' -> ' + OBJECT_NAME(fk.referenced_object_id) + N'.' + rc.name
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
            JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
            JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
            ORDER BY 1;
            """);

        Assert.Equal(
            [
                "FK_Claim_Adjuster_User: Claim.AdjusterId -> User.UserId",
                "FK_Claim_ClaimedBy_User: Claim.ClaimedBy -> User.UserId",
                "FK_Claim_Policy: Claim.PolicyId -> Policy.PolicyId",
                "FK_ClaimHistory_ActionTakenBy_User: ClaimHistory.ActionTakenBy -> User.UserId",
                "FK_ClaimHistory_Claim: ClaimHistory.ClaimId -> Claim.ClaimId",
                "FK_ClaimPayment_Claim: ClaimPayment.ClaimId -> Claim.ClaimId",
                "FK_ClaimPaymentIdempotency_Claim: ClaimPaymentIdempotency.ClaimId -> Claim.ClaimId",
                "FK_ClaimPaymentIdempotency_ClaimPayment: ClaimPaymentIdempotency.PaymentId -> ClaimPayment.PaymentId",
                "FK_Document_Claim: Document.ClaimId -> Claim.ClaimId",
                "FK_Document_UploadedBy_User: Document.UploadedBy -> User.UserId",
                "FK_Policy_User: Policy.UserId -> User.UserId"
            ],
            foreignKeys);
    }

    [Fact]
    public async Task CheckAndDefaultConstraints_MatchTheDesign()
    {
        IReadOnlyList<string> constraints = await _database.QueryAsync<string>(
            """
            SELECT name FROM sys.check_constraints
            UNION ALL
            SELECT name FROM sys.default_constraints
            ORDER BY 1;
            """);

        Assert.Equal(
            [
                "CK_Claim_ApprovedAmount",
                "CK_Claim_ApprovedAmount_ClaimedAmount",
                "CK_Claim_ApprovedAmount_EstimatedLiability",
                "CK_Claim_ClaimedAmount",
                "CK_Claim_EstimatedLiability",
                "CK_Claim_RepairerEstimateAmount",
                "CK_Claim_Status",
                "CK_ClaimHistory_FieldName",
                "CK_ClaimPayment_Amount",
                "CK_ClaimPayment_PaymentStatus",
                "CK_Document_FileSize",
                "CK_Policy_CoverageAmount",
                "CK_Policy_EndDate",
                "CK_Policy_PolicyStatus",
                "CK_User_UserType",
                "DF_ClaimHistory_ActionTakenOn",
                "DF_ClaimPayment_CreatedOn",
                "DF_ClaimPaymentIdempotency_CreatedOn",
                "DF_Document_UploadedOn"
            ],
            constraints);
    }

    [Fact]
    public async Task NonClusteredIndexes_MatchTheDesign()
    {
        IReadOnlyList<string> indexes = await _database.QueryAsync<string>(
            """
            SELECT OBJECT_NAME(i.object_id) + N'.' + i.name
            FROM sys.indexes i
            JOIN sys.tables t ON t.object_id = i.object_id
            WHERE i.type_desc = N'NONCLUSTERED' AND i.is_primary_key = 0 AND i.is_unique_constraint = 0
            ORDER BY 1;
            """);

        Assert.Equal(
            [
                "Claim.IX_Claim_AdjusterId",
                "Claim.IX_Claim_ClaimedBy",
                "Claim.IX_Claim_PolicyId",
                "Claim.IX_Claim_Status",
                "ClaimHistory.IX_ClaimHistory_ClaimId_ActionTakenOn",
                "ClaimPayment.IX_ClaimPayment_ClaimId",
                "Document.IX_Document_ClaimId",
                "Policy.IX_Policy_UserId"
            ],
            indexes);
    }

    [Fact]
    public async Task ColumnTypes_FollowTheConventions()
    {
        IReadOnlyList<ColumnInfo> columns = await _database.QueryAsync<ColumnInfo>(
            """
            SELECT TABLE_NAME AS TableName, COLUMN_NAME AS ColumnName, DATA_TYPE AS DataType,
                   NUMERIC_PRECISION AS NumericPrecision, NUMERIC_SCALE AS NumericScale,
                   CHARACTER_MAXIMUM_LENGTH AS MaxLength, IS_NULLABLE AS IsNullable
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = N'dbo';
            """);

        Assert.Equal(58, columns.Count);

        Assert.All(columns.Where(c => c.DataType == "decimal"), c =>
        {
            Assert.Equal((byte?)18, c.NumericPrecision);
            Assert.Equal(2, c.NumericScale);
        });

        Assert.All(
            columns.Where(c => c.ColumnName.EndsWith("Id") || c.ColumnName is "ClaimedBy" or "ActionTakenBy" or "UploadedBy"),
            c => Assert.Equal("uniqueidentifier", c.DataType));

        Assert.All(
            columns.Where(c => c.ColumnName is "UserType" or "PolicyStatus" or "Status" or "FieldName" or "PaymentStatus"),
            c => Assert.Equal("smallint", c.DataType));

        Assert.Equal("timestamp", Column(columns, "Claim", "RowVersion").DataType);
        Assert.Equal("date", Column(columns, "Claim", "IncidentDate").DataType);
        Assert.Equal("datetime2", Column(columns, "Claim", "CreatedOn").DataType);
        Assert.Equal(("char", 3), (Column(columns, "Policy", "CurrencyCode").DataType, Column(columns, "Policy", "CurrencyCode").MaxLength));
        Assert.Equal(-1, Column(columns, "Claim", "Description").MaxLength);
        Assert.Equal("bigint", Column(columns, "Document", "FileSize").DataType);
        Assert.Equal(("nvarchar", 500), (Column(columns, "ClaimHistory", "Reason").DataType, Column(columns, "ClaimHistory", "Reason").MaxLength));

        string[] nullableColumns =
        [
            "User.PhoneNumber", "Claim.Description", "Claim.UpdatedOn", "Claim.ApprovedAmount",
            "Claim.RepairerEstimateAmount", "ClaimHistory.ActionTakenBy", "ClaimHistory.OldValue",
            "ClaimHistory.NewValue", "ClaimHistory.Reason", "ClaimPayment.PaymentDate", "ClaimPayment.PaymentReference"
        ];

        Assert.Equal(
            nullableColumns.Order(),
            columns.Where(c => c.IsNullable == "YES").Select(c => $"{c.TableName}.{c.ColumnName}").Order());
    }

    [Theory]
    [InlineData(0d, 0d, null, "CK_Claim_ClaimedAmount")]
    [InlineData(100d, -1d, null, "CK_Claim_EstimatedLiability")]
    [InlineData(100d, 50d, 60d, "CK_Claim_ApprovedAmount_EstimatedLiability")]
    [InlineData(100d, 200d, 150d, "CK_Claim_ApprovedAmount_ClaimedAmount")]
    [InlineData(100d, 50d, -1d, "CK_Claim_ApprovedAmount")]
    public async Task ClaimAmountConstraints_RejectInvalidAmounts(
        double claimedAmount, double estimatedLiability, double? approvedAmount, string expectedConstraint)
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        await using var dbContext = _database.CreateDbContext();
        var claim = parties.NewClaim((decimal)claimedAmount, (decimal)estimatedLiability, (decimal?)approvedAmount);

        var exception = await Assert.ThrowsAsync<SqlException>(() => new ClaimRepository(dbContext, TestMappers.Mapper).CreateAsync(claim));

        Assert.Equal(CheckOrForeignKeyViolation, exception.Number);
        Assert.Contains(expectedConstraint, exception.Message);
    }

    [Fact]
    public async Task ClaimNumber_MustBeUnique()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        await using var dbContext = _database.CreateDbContext();
        var repository = new ClaimRepository(dbContext, TestMappers.Mapper);
        var first = parties.NewClaim();
        await repository.CreateAsync(first);

        var duplicate = parties.NewClaim();
        duplicate.ClaimNumber = first.ClaimNumber;

        var exception = await Assert.ThrowsAsync<SqlException>(() => repository.CreateAsync(duplicate));
        Assert.Equal(UniqueConstraintViolation, exception.Number);
    }

    [Theory]
    [InlineData(
        "INSERT INTO dbo.Policy VALUES (NEWID(), '2026-02-01', @UserId, @Number, N'P', 100, '2026-01-01', 'GBP', 1);",
        "CK_Policy_EndDate")]
    [InlineData(
        "INSERT INTO dbo.Policy VALUES (NEWID(), '2026-01-01', @UserId, @Number, N'P', -1, '2026-12-31', 'GBP', 1);",
        "CK_Policy_CoverageAmount")]
    [InlineData(
        "INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus) VALUES (NEWID(), @ClaimId, 0, 1);",
        "CK_ClaimPayment_Amount")]
    [InlineData(
        "INSERT INTO dbo.[User] VALUES (NEWID(), N'U', @Number, NULL, 9);",
        "CK_User_UserType")]
    [InlineData(
        "INSERT INTO dbo.Document (DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy) VALUES (NEWID(), @ClaimId, N'a', N'b', N'c', -1, N'd', @UserId);",
        "CK_Document_FileSize")]
    [InlineData(
        "INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus) VALUES (NEWID(), NEWID(), 10, 1);",
        "FK_ClaimPayment_Claim")]
    public async Task OtherConstraints_RejectInvalidRows(string insertSql, string expectedConstraint)
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        var claim = parties.NewClaim();
        await using (var dbContext = _database.CreateDbContext())
        {
            await new ClaimRepository(dbContext, TestMappers.Mapper).CreateAsync(claim);
        }

        await using var connection = new SqlConnection(_database.ConnectionString);

        var exception = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(
            insertSql,
            new { UserId = parties.ClaimantId, ClaimId = claim.ClaimId, Number = $"{Guid.NewGuid():N}" }));

        Assert.Equal(CheckOrForeignKeyViolation, exception.Number);
        Assert.Contains(expectedConstraint, exception.Message);
    }

    private static ColumnInfo Column(IEnumerable<ColumnInfo> columns, string table, string column) =>
        Assert.Single(columns, c => c.TableName == table && c.ColumnName == column);

    private sealed class ColumnInfo
    {
        public string TableName { get; set; } = string.Empty;

        public string ColumnName { get; set; } = string.Empty;

        public string DataType { get; set; } = string.Empty;

        public byte? NumericPrecision { get; set; }

        public int? NumericScale { get; set; }

        public int? MaxLength { get; set; }

        public string IsNullable { get; set; } = string.Empty;
    }
}
