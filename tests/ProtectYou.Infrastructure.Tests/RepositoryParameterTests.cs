using System.Data;
using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Repositories;
using ProtectYou.Infrastructure.Tests.Fakes;

namespace ProtectYou.Infrastructure.Tests;

/// <summary>
/// Proves repositories hand Dapper a database model (SMALLINT as <see cref="DbType.Int16"/>),
/// not a Core entity. Dapper sends an enum as <see cref="DbType.Int32"/> and an enum name as text.
/// Inserts throw because the fake returns no row for OUTPUT; the parameters are recorded first.
/// </summary>
public sealed class RepositoryParameterTests
{
    [Fact]
    public async Task ClaimRepository_Create_SendsStatusAsSmallint()
    {
        RecordedCommand command = await RecordInsertAsync(dbContext =>
            new ClaimRepository(dbContext, TestMappers.Mapper).CreateAsync(new Claim
            {
                ClaimNumber = "CLM-1",
                Status = ClaimStatus.UnderReview,
                ClaimedAmount = 100m,
                IncidentDate = new DateOnly(2026, 1, 1),
                EstimatedLiability = 50m
            }));

        AssertSmallint(command, "Status", (short)ClaimStatus.UnderReview);
    }

    [Fact]
    public async Task ClaimHistoryRepository_Create_SendsFieldNameAsSmallint()
    {
        RecordedCommand command = await RecordInsertAsync(dbContext =>
            new ClaimHistoryRepository(dbContext, TestMappers.Mapper).CreateAsync(new ClaimHistory
            {
                ClaimId = Guid.NewGuid(),
                FieldName = ClaimHistoryField.ApprovedAmount,
                NewValue = "100.00"
            }));

        AssertSmallint(command, "FieldName", (short)ClaimHistoryField.ApprovedAmount);
    }

    [Fact]
    public async Task ClaimPaymentRepository_Create_SendsPaymentStatusAsSmallint()
    {
        RecordedCommand command = await RecordInsertAsync(dbContext =>
            new ClaimPaymentRepository(dbContext, TestMappers.Mapper).CreateAsync(new ClaimPayment
            {
                ClaimId = Guid.NewGuid(),
                Amount = 10m,
                PaymentStatus = PaymentStatus.Completed
            }));

        AssertSmallint(command, "PaymentStatus", (short)PaymentStatus.Completed);
    }

    [Fact]
    public async Task QueriesFilteredByEnum_SendTheSmallintValue()
    {
        var factory = new FakeConnectionFactory();
        await using var dbContext = new ProtectYouDbContext(factory);

        await new UserRepository(dbContext, TestMappers.Mapper).GetByUserTypeAsync(UserType.PartnerRepairer);
        await new ClaimRepository(dbContext, TestMappers.Mapper).GetClaimsByStatusAsync(ClaimStatus.Settled);

        FakeDbConnection connection = Assert.Single(factory.CreatedConnections);
        Assert.Equal(2, connection.RecordedCommands.Count);
        AssertSmallint(connection.RecordedCommands[0], "UserType", (short)UserType.PartnerRepairer);
        AssertSmallint(connection.RecordedCommands[1], "Status", (short)ClaimStatus.Settled);
    }

    [Fact]
    public async Task ClaimRepository_Search_SendsTypedFilterAndPagingParameters()
    {
        var factory = new FakeConnectionFactory();
        await using var dbContext = new ProtectYouDbContext(factory);
        Guid adjusterId = Guid.NewGuid();

        // The fake returns no count, so only the count query runs.
        PagedResult<ClaimListItem> page = await new ClaimRepository(dbContext, TestMappers.Mapper).SearchAsync(
            new ClaimListCriteria
            {
                AdjusterId = adjusterId,
                Status = ClaimStatus.Approved,
                IncidentDateFrom = new DateOnly(2026, 1, 1),
                IncidentDateTo = new DateOnly(2026, 6, 30),
                ClaimNumberSearch = "50%_[x]\\",
                PageNumber = int.MaxValue,
                PageSize = 100
            });

        Assert.Empty(page.Items);
        RecordedCommand command = Assert.Single(Assert.Single(factory.CreatedConnections).RecordedCommands);
        AssertSmallint(command, "Status", (short)ClaimStatus.Approved);
        AssertParameter(command, "AdjusterId", DbType.Guid, adjusterId);
        AssertParameter(command, "IncidentDateFrom", DbType.Date, new DateOnly(2026, 1, 1));
        AssertParameter(command, "IncidentDateTo", DbType.Date, new DateOnly(2026, 6, 30));
        AssertParameter(command, "ClaimNumberPattern", DbType.String, @"%50\%\_\[x]\\%");
        AssertParameter(command, "Offset", DbType.Int64, (long)(int.MaxValue - 1) * 100);
        AssertParameter(command, "PageSize", DbType.Int32, 100);
    }

    [Fact]
    public async Task ClaimRepository_Search_WithoutFilters_SendsTypedNulls()
    {
        var factory = new FakeConnectionFactory();
        await using var dbContext = new ProtectYouDbContext(factory);

        await new ClaimRepository(dbContext, TestMappers.Mapper).SearchAsync(
            new ClaimListCriteria { PageNumber = 1, PageSize = 10 });

        RecordedCommand command = Assert.Single(Assert.Single(factory.CreatedConnections).RecordedCommands);
        AssertParameter(command, "AdjusterId", DbType.Guid, null);
        AssertParameter(command, "Status", DbType.Int16, null);
        AssertParameter(command, "IncidentDateFrom", DbType.Date, null);
        AssertParameter(command, "IncidentDateTo", DbType.Date, null);
        AssertParameter(command, "ClaimNumberPattern", DbType.String, null);
        AssertParameter(command, "Offset", DbType.Int64, 0L);
    }

    [Fact]
    public async Task ClaimRepository_CountByStatus_SendsTypedFilters_WithStatusAlwaysNull()
    {
        var factory = new FakeConnectionFactory();
        await using var dbContext = new ProtectYouDbContext(factory);
        Guid adjusterId = Guid.NewGuid();

        IReadOnlyDictionary<ClaimStatus, int> counts = await new ClaimRepository(dbContext, TestMappers.Mapper)
            .CountByStatusAsync(new ClaimListCriteria
            {
                AdjusterId = adjusterId,
                Status = ClaimStatus.Approved,
                IncidentDateFrom = new DateOnly(2026, 1, 1),
                IncidentDateTo = new DateOnly(2026, 6, 30),
                ClaimNumberSearch = "50%"
            });

        Assert.Empty(counts);
        RecordedCommand command = Assert.Single(Assert.Single(factory.CreatedConnections).RecordedCommands);
        Assert.Contains("GROUP BY Status", command.CommandText);
        AssertParameter(command, "AdjusterId", DbType.Guid, adjusterId);
        AssertParameter(command, "Status", DbType.Int16, null);
        AssertParameter(command, "IncidentDateFrom", DbType.Date, new DateOnly(2026, 1, 1));
        AssertParameter(command, "IncidentDateTo", DbType.Date, new DateOnly(2026, 6, 30));
        AssertParameter(command, "ClaimNumberPattern", DbType.String, @"%50\%%");
        Assert.DoesNotContain(command.Parameters, parameter => parameter.Name is "Offset" or "PageSize");
    }

    [Fact]
    public async Task ClaimRepository_ExposureByCurrency_SendsTypedFilters_AndTheStatusValues()
    {
        var factory = new FakeConnectionFactory();
        await using var dbContext = new ProtectYouDbContext(factory);
        Guid adjusterId = Guid.NewGuid();

        IReadOnlyList<CurrencyExposure> exposure = await new ClaimRepository(dbContext, TestMappers.Mapper)
            .GetExposureByCurrencyAsync(new ClaimListCriteria
            {
                AdjusterId = adjusterId,
                Status = ClaimStatus.Approved,
                IncidentDateFrom = new DateOnly(2026, 1, 1),
                ClaimNumberSearch = "CLM"
            });

        Assert.Empty(exposure);
        RecordedCommand command = Assert.Single(Assert.Single(factory.CreatedConnections).RecordedCommands);
        Assert.Contains("GROUP BY policy.CurrencyCode", command.CommandText);
        AssertParameter(command, "AdjusterId", DbType.Guid, adjusterId);
        AssertParameter(command, "Status", DbType.Int16, null);
        AssertParameter(command, "IncidentDateFrom", DbType.Date, new DateOnly(2026, 1, 1));
        AssertParameter(command, "IncidentDateTo", DbType.Date, null);
        AssertParameter(command, "ClaimNumberPattern", DbType.String, "%CLM%");
        AssertParameter(command, "Settled", DbType.Int16, (short)ClaimStatus.Settled);
        AssertParameter(command, "Rejected", DbType.Int16, (short)ClaimStatus.Rejected);
        AssertParameter(command, "Approved", DbType.Int16, (short)ClaimStatus.Approved);
        AssertParameter(command, "PartiallyApproved", DbType.Int16, (short)ClaimStatus.PartiallyApproved);
        AssertParameter(command, "PartiallySettled", DbType.Int16, (short)ClaimStatus.PartiallySettled);
        AssertParameter(command, "Completed", DbType.Int16, (short)PaymentStatus.Completed);
        Assert.DoesNotContain(command.Parameters, parameter => parameter.Name is "Offset" or "PageSize");
    }

    [Theory]
    [InlineData("CLM-1", "%CLM-1%")]
    [InlineData("50%", @"%50\%%")]
    [InlineData("A_B", @"%A\_B%")]
    [InlineData("[A]", @"%\[A]%")]
    [InlineData(@"A\B", @"%A\\B%")]
    [InlineData(@"\%", @"%\\\%%")]
    public void ToContainsPattern_EscapesLikeWildcardsAndTheEscapeCharacter(string search, string expected)
    {
        Assert.Equal(expected, ClaimRepository.ToContainsPattern(search));
    }

    private static void AssertParameter(RecordedCommand command, string name, DbType dbType, object? expected)
    {
        RecordedParameter parameter = Assert.Single(command.Parameters, candidate =>
            candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            || candidate.Name.Equals("@" + name, StringComparison.OrdinalIgnoreCase));

        Assert.Equal(dbType, parameter.DbType);
        Assert.Equal(expected ?? DBNull.Value, parameter.Value ?? DBNull.Value);
    }

    private static async Task<RecordedCommand> RecordInsertAsync(Func<ProtectYouDbContext, Task> action)
    {
        var factory = new FakeConnectionFactory();
        await using var dbContext = new ProtectYouDbContext(factory);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => action(dbContext));

        return Assert.Single(Assert.Single(factory.CreatedConnections).RecordedCommands);
    }

    private static void AssertSmallint(RecordedCommand command, string name, short expected)
    {
        RecordedParameter parameter = Assert.Single(command.Parameters, candidate =>
            candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            || candidate.Name.Equals("@" + name, StringComparison.OrdinalIgnoreCase));

        Assert.Equal(DbType.Int16, parameter.DbType);
        Assert.Equal(expected, parameter.Value);
    }
}
