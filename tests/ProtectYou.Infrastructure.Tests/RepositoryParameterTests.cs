using System.Data;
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
