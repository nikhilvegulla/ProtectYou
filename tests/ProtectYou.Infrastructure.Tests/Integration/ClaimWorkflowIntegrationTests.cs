using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Application.Services;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>
/// The claim details and status-change services running on the real repositories, unit of work and
/// SQL Server: data scoping, settlement amounts, the claim/history transaction, ROWVERSION conflicts
/// and rollback.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimWorkflowIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerDatabaseFixture _database;
    private readonly ServiceProvider _provider;
    private ClaimParties _parties = null!;

    public ClaimWorkflowIntegrationTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _provider = database.CreateServiceProvider();
    }

    public async Task InitializeAsync() => _parties = await ClaimParties.CreateAsync(_database);

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    [Fact]
    public async Task Details_ReturnClaimAndRelatedData_OnlyForTheRequestedClaim()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.PartiallySettled, approvedAmount: 1_500m);
        Claim otherClaim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await AddPaymentAsync(unitOfWork, claim.ClaimId, 500m, PaymentStatus.Completed);
        await AddPaymentAsync(unitOfWork, claim.ClaimId, 250.25m, PaymentStatus.Completed);
        await AddPaymentAsync(unitOfWork, claim.ClaimId, 100m, PaymentStatus.Pending);
        await AddPaymentAsync(unitOfWork, claim.ClaimId, 50m, PaymentStatus.Failed);
        await AddPaymentAsync(unitOfWork, otherClaim.ClaimId, 2_000m, PaymentStatus.Completed);
        await unitOfWork.Documents.CreateAsync(_parties.NewDocument(claim.ClaimId));
        await unitOfWork.Documents.CreateAsync(_parties.NewDocument(otherClaim.ClaimId));
        await unitOfWork.ClaimHistory.CreateAsync(_parties.NewStatusHistory(claim.ClaimId, ClaimStatus.Submitted, ClaimStatus.UnderReview));
        await unitOfWork.ClaimHistory.CreateAsync(_parties.NewStatusHistory(claim.ClaimId, ClaimStatus.UnderReview, ClaimStatus.PartiallyApproved));
        await unitOfWork.ClaimHistory.CreateAsync(_parties.NewStatusHistory(otherClaim.ClaimId, ClaimStatus.Submitted, ClaimStatus.UnderReview));

        ServiceResult<ClaimDetails> result =
            await new ClaimDetailsService(unitOfWork).GetClaimDetailsAsync(claim.ClaimId);

        Assert.True(result.Succeeded);
        ClaimDetails details = result.Value!;
        Assert.Equal(claim.ClaimNumber, details.ClaimNumber);
        Assert.Equal(ClaimStatus.PartiallySettled, details.Status);
        Assert.Equal(claim.RowVersion, details.RowVersion);

        Assert.Equal(_parties.ClaimantId, details.Claimant!.UserId);
        Assert.Equal($"Claimant {_parties.ClaimantId:N}", details.Claimant.Name);
        Assert.Equal($"{_parties.ClaimantId:N}@example.test", details.Claimant.Email);
        Assert.Equal(_parties.AdjusterId, details.Adjuster!.UserId);
        Assert.Equal(_parties.PolicyId, details.Policy!.PolicyId);
        Assert.Equal($"POL-{_parties.PolicyId:N}", details.Policy.PolicyNumber);
        Assert.Equal("GBP", details.Policy.CurrencyCode);
        Assert.Equal(10_000m, details.Policy.CoverageAmount);

        Assert.Equal(750.25m, details.PaymentSummary.SettledAmount);
        Assert.Equal(749.75m, details.PaymentSummary.RemainingAmount);
        Assert.Equal(4, details.PaymentSummary.Payments.Count);
        Assert.Single(details.Documents);
        Assert.Equal(
            ["PartiallyApproved", "UnderReview"],
            details.History.Select(entry => entry.NewValue));
    }

    [Fact]
    public async Task Details_AreReadFromOneSnapshot_SoAPaymentCommittedDuringTheReadIsNotHalfIncluded()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        bool otherWriteCommitted = false;

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        var claims = new ConcurrentEditClaimRepository(scope.ServiceProvider.GetRequiredService<IClaimRepository>(), async claimId =>
        {
            // Right after the claim row is read, another request completes a payment: payment, claim status and
            // history committed together. The 5-second timeout turns any lock held by the reader into a failure.
            await using var connection = new SqlConnection(_database.ConnectionString);
            await connection.OpenAsync();
            await connection.ExecuteAsync(
                """
                BEGIN TRANSACTION;
                INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate)
                VALUES (NEWID(), @ClaimId, 500, 2, SYSUTCDATETIME());
                UPDATE dbo.Claim SET Status = 7, UpdatedOn = SYSUTCDATETIME() WHERE ClaimId = @ClaimId;
                INSERT INTO dbo.ClaimHistory (ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue)
                VALUES (NEWID(), @ClaimId, @UserId, 1, N'Approved', N'PartiallySettled');
                COMMIT;
                """,
                new { ClaimId = claimId, UserId = _parties.AdjusterId },
                commandTimeout: 5);
            otherWriteCommitted = true;
        });
        IUnitOfWork unitOfWork = TestUnitOfWork.Create(scope.ServiceProvider, claims: claims);

        ServiceResult<ClaimDetails> result = await new ClaimDetailsService(unitOfWork).GetClaimDetailsAsync(claim.ClaimId);

        // The writer was not blocked by the read, and the read did not see any part of its change: under READ
        // COMMITTED the later queries would have returned the new payment and history with the old status.
        Assert.True(otherWriteCommitted);
        Assert.False(unitOfWork.HasActiveTransaction);
        ClaimDetails details = result.Value!;
        Assert.Equal(ClaimStatus.Approved, details.Status);
        Assert.Empty(details.PaymentSummary.Payments);
        Assert.Equal((0m, 2_000m), (details.PaymentSummary.SettledAmount, details.PaymentSummary.RemainingAmount));
        Assert.Empty(details.History);

        // The next read sees all of it.
        await using AsyncServiceScope next = _provider.CreateAsyncScope();
        ClaimDetails fresh = (await new ClaimDetailsService(next.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .GetClaimDetailsAsync(claim.ClaimId)).Value!;
        Assert.Equal(ClaimStatus.PartiallySettled, fresh.Status);
        Assert.Single(fresh.PaymentSummary.Payments);
        Assert.Equal((500m, 1_500m), (fresh.PaymentSummary.SettledAmount, fresh.PaymentSummary.RemainingAmount));
        Assert.Single(fresh.History);
        Assert.NotEqual(details.RowVersion, fresh.RowVersion);
    }

    [Fact]
    public async Task Details_ForMissingClaim_ReturnNotFound()
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();

        ServiceResult<ClaimDetails> result = await new ClaimDetailsService(
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>()).GetClaimDetailsAsync(Guid.NewGuid());

        Assert.Equal(ServiceResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task StatusChange_PersistsStatusAndHistoryTogether()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Submitted);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        ServiceResult<ClaimStatusUpdateResult> result = await StatusService(unitOfWork).UpdateStatusAsync(
            claim.ClaimId, Request(ClaimStatus.UnderReview, claim.RowVersion, "Awaiting assessor visit"));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.False(unitOfWork.HasActiveTransaction);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.UnderReview, stored.Status);
        Assert.Equal(stored.RowVersion, result.Value!.RowVersion);
        Assert.NotEqual(claim.RowVersion, stored.RowVersion);
        Assert.Equal(stored.UpdatedOn, result.Value.UpdatedOn);

        StoredHistory history = Assert.Single(await ReadHistoryAsync(claim.ClaimId));
        Assert.Equal((short)ClaimHistoryField.Status, history.FieldName);
        Assert.Equal("Submitted", history.OldValue);
        Assert.Equal("UnderReview", history.NewValue);
        Assert.Equal("Awaiting assessor visit", history.Reason);
        Assert.Equal(_parties.AdjusterId, history.ActionTakenBy);
    }

    [Theory]
    [InlineData(ClaimStatus.UnderReview, 2_000.0, 0.0, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.UnderReview, 1_500.0, 0.0, ClaimStatus.PartiallyApproved)]
    [InlineData(ClaimStatus.Approved, 2_000.0, 1_200.0, ClaimStatus.PartiallySettled)]
    [InlineData(ClaimStatus.Approved, 2_000.0, 2_000.0, ClaimStatus.Settled)]
    public async Task StatusChange_ToAFinancialStatus_IsRejected_EvenWhenTheAmountsWouldSupportIt(
        ClaimStatus currentStatus, double approvedAmount, double completedPayments, ClaimStatus requestedStatus)
    {
        // Estimated liability is 2,000, so every case matches the amount conditions of the requested status;
        // before the restriction, each of these requests succeeded.
        Claim claim = await InsertClaimAsync(currentStatus, approvedAmount: (decimal)approvedAmount);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        if (completedPayments > 0)
        {
            await AddPaymentAsync(unitOfWork, claim.ClaimId, (decimal)completedPayments, PaymentStatus.Completed);
        }

        ServiceResult<ClaimStatusUpdateResult> result = await StatusService(unitOfWork).UpdateStatusAsync(
            claim.ClaimId, Request(requestedStatus, claim.RowVersion));

        Assert.Equal(ServiceResultStatus.Invalid, result.Status);
        Assert.Contains("NewStatus", result.ValidationErrors.Keys);
        Assert.False(unitOfWork.HasActiveTransaction);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)currentStatus, stored.Status);
        Assert.Equal(claim.RowVersion, stored.RowVersion);
        Assert.Null(stored.UpdatedOn);
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    [Theory]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.PendingInformation)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.PendingInformation, ClaimStatus.UnderReview)]
    public async Task StatusChange_ManualWorkflowTransitions_ArePersistedWithHistory(ClaimStatus from, ClaimStatus to)
    {
        Claim claim = await InsertClaimAsync(from);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        ServiceResult<ClaimStatusUpdateResult> result = await StatusService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .UpdateStatusAsync(claim.ClaimId, Request(to, claim.RowVersion));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal((short)to, (await ReadClaimAsync(claim.ClaimId)).Status);
        StoredHistory history = Assert.Single(await ReadHistoryAsync(claim.ClaimId));
        Assert.Equal((from.ToString(), to.ToString()), (history.OldValue, history.NewValue));
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.PendingInformation)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.PartiallySettled, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Rejected, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.Settled, ClaimStatus.PendingInformation)]
    public async Task StatusChange_ManualStatusOutsideTheLifecycle_Returns409(ClaimStatus from, ClaimStatus to)
    {
        Claim claim = await InsertClaimAsync(from);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        ServiceResult<ClaimStatusUpdateResult> result = await StatusService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .UpdateStatusAsync(claim.ClaimId, Request(to, claim.RowVersion));

        Assert.Equal(ServiceErrorCodes.InvalidStatusTransition, result.Error!.Code);
        Assert.Equal((short)from, (await ReadClaimAsync(claim.ClaimId)).Status);
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    [Fact]
    public async Task StatusChange_WithStaleRowVersion_Returns409_AndKeepsTheEarlierChange()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Submitted);

        await using (AsyncServiceScope first = _provider.CreateAsyncScope())
        {
            ServiceResult<ClaimStatusUpdateResult> firstResult = await StatusService(first.ServiceProvider.GetRequiredService<IUnitOfWork>())
                .UpdateStatusAsync(claim.ClaimId, Request(ClaimStatus.UnderReview, claim.RowVersion));
            Assert.True(firstResult.Succeeded);
        }

        await using AsyncServiceScope second = _provider.CreateAsyncScope();
        ServiceResult<ClaimStatusUpdateResult> staleResult = await StatusService(second.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .UpdateStatusAsync(claim.ClaimId, Request(ClaimStatus.PendingInformation, claim.RowVersion));

        Assert.Equal(ServiceResultStatus.Conflict, staleResult.Status);
        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, staleResult.Error!.Code);
        Assert.Equal((short)ClaimStatus.UnderReview, (await ReadClaimAsync(claim.ClaimId)).Status);
        Assert.Single(await ReadHistoryAsync(claim.ClaimId));
    }

    [Fact]
    public async Task StatusChange_WhenTheRowChangesBetweenReadAndWrite_Returns409_AndWritesNothing()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Submitted);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        var claims = new ConcurrentEditClaimRepository(
            services.GetRequiredService<IClaimRepository>(),
            claimId => _database.ExecuteAsync(
                "UPDATE dbo.Claim SET Description = @Description WHERE ClaimId = @ClaimId;",
                new { Description = ConcurrentEditClaimRepository.OtherUsersDescription, ClaimId = claimId }));
        IUnitOfWork unitOfWork = TestUnitOfWork.Create(services, claims: claims);

        ServiceResult<ClaimStatusUpdateResult> result = await StatusService(unitOfWork).UpdateStatusAsync(
            claim.ClaimId, Request(ClaimStatus.UnderReview, claim.RowVersion));

        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, result.Error!.Code);
        Assert.False(unitOfWork.HasActiveTransaction);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.Submitted, stored.Status);
        Assert.Equal(ConcurrentEditClaimRepository.OtherUsersDescription, stored.Description);
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    [Fact]
    public async Task StatusChange_WhenHistoryInsertFails_RollsBackTheClaimUpdate()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Submitted);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        var history = new ForeignKeyViolatingHistoryRepository(services.GetRequiredService<IClaimHistoryRepository>());
        IUnitOfWork unitOfWork = TestUnitOfWork.Create(services, history: history);

        await Assert.ThrowsAsync<SqlException>(() => StatusService(unitOfWork).UpdateStatusAsync(
            claim.ClaimId, Request(ClaimStatus.UnderReview, claim.RowVersion)));

        Assert.True(history.InsertAttempted);
        Assert.False(unitOfWork.HasActiveTransaction);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.Submitted, stored.Status);
        Assert.Equal(claim.RowVersion, stored.RowVersion);
        Assert.Null(stored.UpdatedOn);
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    private ClaimStatusService StatusService(IUnitOfWork unitOfWork) =>
        new(unitOfWork, new TestUserContext(_parties.AdjusterId), new UpdateClaimStatusRequestValidator());

    private static UpdateClaimStatusRequest Request(ClaimStatus newStatus, byte[] rowVersion, string? reason = null) => new()
    {
        NewStatus = newStatus,
        RowVersion = rowVersion.ToArray(),
        Reason = reason
    };

    /// <summary>Inserts a committed claim in the given status.</summary>
    private async Task<Claim> InsertClaimAsync(ClaimStatus status, decimal? approvedAmount = null)
    {
        Claim claim = _parties.NewClaim(approvedAmount: approvedAmount);
        claim.Status = status;

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims.CreateAsync(claim);
        return claim;
    }

    private static Task AddPaymentAsync(IUnitOfWork unitOfWork, Guid claimId, decimal amount, PaymentStatus status) =>
        unitOfWork.ClaimPayments.CreateAsync(new ClaimPayment { ClaimId = claimId, Amount = amount, PaymentStatus = status });

    private async Task<StoredClaim> ReadClaimAsync(Guid claimId) => Assert.Single(await _database.QueryAsync<StoredClaim>(
        "SELECT Status, Description, UpdatedOn, RowVersion FROM dbo.Claim WHERE ClaimId = @ClaimId;",
        new { ClaimId = claimId }));

    private Task<IReadOnlyList<StoredHistory>> ReadHistoryAsync(Guid claimId) => _database.QueryAsync<StoredHistory>(
        "SELECT FieldName, OldValue, NewValue, Reason, ActionTakenBy FROM dbo.ClaimHistory WHERE ClaimId = @ClaimId;",
        new { ClaimId = claimId });

    private sealed class StoredClaim
    {
        public short Status { get; set; }

        public string? Description { get; set; }

        public DateTime? UpdatedOn { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }

    private sealed class StoredHistory
    {
        public short FieldName { get; set; }

        public string? OldValue { get; set; }

        public string? NewValue { get; set; }

        public string? Reason { get; set; }

        public Guid? ActionTakenBy { get; set; }
    }

    /// <summary>
    /// Simulates another user: right after the service reads the claim, <paramref name="otherUsersWrite"/>
    /// commits a change on a separate connection (for example so a ROWVERSION-guarded update finds a newer
    /// row version, or so a multi-query read is interleaved with a write).
    /// </summary>
    private sealed class ConcurrentEditClaimRepository(IClaimRepository inner, Func<Guid, Task> otherUsersWrite)
        : IClaimRepository
    {
        public const string OtherUsersDescription = "Changed by another adjuster.";

        public async Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default)
        {
            Claim? claim = await inner.GetByIdAsync(claimId, cancellationToken);
            await otherUsersWrite(claimId);
            return claim;
        }

        public Task<bool> UpdateAsync(Claim claim, CancellationToken cancellationToken = default) =>
            inner.UpdateAsync(claim, cancellationToken);

        public Task<Claim?> GetByIdForUpdateAsync(Guid claimId, CancellationToken cancellationToken = default) =>
            inner.GetByIdForUpdateAsync(claimId, cancellationToken);

        public Task<Claim?> GetByClaimNumberAsync(string claimNumber, CancellationToken cancellationToken = default) =>
            inner.GetByClaimNumberAsync(claimNumber, cancellationToken);

        public Task<IReadOnlyList<Claim>> GetClaimsByAdjusterAsync(Guid adjusterId, CancellationToken cancellationToken = default) =>
            inner.GetClaimsByAdjusterAsync(adjusterId, cancellationToken);

        public Task<IReadOnlyList<Claim>> GetClaimsByStatusAsync(ClaimStatus status, CancellationToken cancellationToken = default) =>
            inner.GetClaimsByStatusAsync(status, cancellationToken);

        public Task<PagedResult<ClaimListItem>> SearchAsync(ClaimListCriteria criteria, CancellationToken cancellationToken = default) =>
            inner.SearchAsync(criteria, cancellationToken);

        public Task<IReadOnlyDictionary<ClaimStatus, int>> CountByStatusAsync(
            ClaimListCriteria criteria, CancellationToken cancellationToken = default) =>
            inner.CountByStatusAsync(criteria, cancellationToken);

        public Task<IReadOnlyList<CurrencyExposure>> GetExposureByCurrencyAsync(
            ClaimListCriteria criteria, CancellationToken cancellationToken = default) =>
            inner.GetExposureByCurrencyAsync(criteria, cancellationToken);

        public Task CreateAsync(Claim claim, CancellationToken cancellationToken = default) =>
            inner.CreateAsync(claim, cancellationToken);
    }
}
