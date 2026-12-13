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
/// Financial assessment, approval, payments and the payment and history reads, running on the real
/// repositories, unit of work and SQL Server: amounts and statuses written together with their history,
/// ROWVERSION conflicts, rollback, and the claim-row lock that serialises payments.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimFinancialIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerDatabaseFixture _database;
    private readonly ServiceProvider _provider;
    private ClaimParties _parties = null!;

    public ClaimFinancialIntegrationTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _provider = database.CreateServiceProvider();
    }

    public async Task InitializeAsync() => _parties = await ClaimParties.CreateAsync(_database);

    public async Task DisposeAsync() => await _provider.DisposeAsync();

    // ---------------------------------------------------------------- Financial assessment

    [Fact]
    public async Task Assessment_UpdatesBothAmounts_AndRecordsEachChange()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        ServiceResult<ClaimFinancialAssessmentResult> result = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(2_400m, 2_300.50m, claim.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal(2_400m, stored.EstimatedLiability);
        Assert.Equal(2_300.50m, stored.RepairerEstimateAmount);
        Assert.Equal(stored.RowVersion, result.Value!.RowVersion);
        Assert.NotEqual(claim.RowVersion, stored.RowVersion);
        Assert.Equal(2_400m, result.Value.EstimatedLiability);

        IReadOnlyList<StoredHistory> history = await ReadHistoryAsync(claim.ClaimId);
        Assert.Equal(2, history.Count);
        StoredHistory liability = Assert.Single(history, h => h.FieldName == (short)ClaimHistoryField.EstimatedLiability);
        Assert.Equal(("2000.00", "2400.00"), (liability.OldValue, liability.NewValue));
        StoredHistory repairer = Assert.Single(history, h => h.FieldName == (short)ClaimHistoryField.RepairerEstimateAmount);
        Assert.Equal(("1850.40", "2300.50"), (repairer.OldValue, repairer.NewValue));
        Assert.All(history, h => Assert.Equal(_parties.AdjusterId, h.ActionTakenBy));
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted)]
    [InlineData(ClaimStatus.Approved)]
    [InlineData(ClaimStatus.PartiallyApproved)]
    [InlineData(ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.PartiallySettled)]
    [InlineData(ClaimStatus.Settled)]
    public async Task Assessment_OutsideTheReviewStates_Returns409_AndWritesNothing(ClaimStatus status)
    {
        Claim claim = await InsertClaimAsync(status);

        ServiceResult<ClaimFinancialAssessmentResult> result = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(2_400m, null, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.AssessmentNotAllowed, result.Error!.Code);
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Assessment_InPendingInformation_IsAllowed_AndNullClearsTheRepairerEstimate()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.PendingInformation);

        ServiceResult<ClaimFinancialAssessmentResult> result = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(claim.EstimatedLiability, null, claim.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Null((await ReadClaimAsync(claim.ClaimId)).RepairerEstimateAmount);
        StoredHistory entry = Assert.Single(await ReadHistoryAsync(claim.ClaimId));
        Assert.Equal((short)ClaimHistoryField.RepairerEstimateAmount, entry.FieldName);
        Assert.Equal(("1850.40", (string?)null), (entry.OldValue, entry.NewValue));
    }

    [Fact]
    public async Task Assessment_WithTheCurrentAmounts_WritesNothing()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        ServiceResult<ClaimFinancialAssessmentResult> result = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(2_000.00m, 1_850.40m, claim.RowVersion)));

        Assert.True(result.Succeeded);
        Assert.Equal(claim.RowVersion, result.Value!.RowVersion);
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Assessment_BelowAnAlreadyApprovedAmount_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview, approvedAmount: 1_500m);

        ServiceResult<ClaimFinancialAssessmentResult> result = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(1_499.99m, null, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.AssessmentNotAllowed, result.Error!.Code);
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Assessment_WithAStaleRowVersion_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);
        Assert.True((await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(2_100m, null, claim.RowVersion)))).Succeeded);

        ServiceResult<ClaimFinancialAssessmentResult> stale = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(2_200m, null, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, stale.Error!.Code);
        Assert.Equal(2_100m, (await ReadClaimAsync(claim.ClaimId)).EstimatedLiability);
    }

    [Fact]
    public async Task Assessment_ForAMissingClaim_ReturnsNotFound()
    {
        ServiceResult<ClaimFinancialAssessmentResult> result = await WithFinancial(service => service.UpdateAssessmentAsync(
            Guid.NewGuid(), Assessment(100m, null, new byte[8])));

        Assert.Equal(ServiceResultStatus.NotFound, result.Status);
    }

    // ---------------------------------------------------------------- Approval

    [Fact]
    public async Task Approval_OfTheFullLiability_MakesTheClaimApproved_WithHistory()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        ServiceResult<ClaimApprovalResult> result = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(2_000m, claim.RowVersion, "  Approved based on assessment  ")));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal(ClaimStatus.UnderReview, result.Value!.PreviousStatus);
        Assert.Equal(ClaimStatus.Approved, result.Value.Status);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.Approved, stored.Status);
        Assert.Equal(2_000m, stored.ApprovedAmount);
        Assert.Equal(stored.RowVersion, result.Value.RowVersion);

        IReadOnlyList<StoredHistory> history = await ReadHistoryAsync(claim.ClaimId);
        Assert.Equal(2, history.Count);
        StoredHistory amount = Assert.Single(history, h => h.FieldName == (short)ClaimHistoryField.ApprovedAmount);
        Assert.Equal(((string?)null, "2000.00"), (amount.OldValue, amount.NewValue));
        StoredHistory status = Assert.Single(history, h => h.FieldName == (short)ClaimHistoryField.Status);
        Assert.Equal(("UnderReview", "Approved"), (status.OldValue, status.NewValue));
        Assert.All(history, h => Assert.Equal("Approved based on assessment", h.Reason));
    }

    [Fact]
    public async Task Approval_BelowTheLiability_MakesTheClaimPartiallyApproved()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        ServiceResult<ClaimApprovalResult> result = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(1_500m, claim.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal(ClaimStatus.PartiallyApproved, result.Value!.Status);
        Assert.Equal((short)ClaimStatus.PartiallyApproved, (await ReadClaimAsync(claim.ClaimId)).Status);
    }

    [Fact]
    public async Task Approval_AboveTheEstimatedLiability_Returns409_AndWritesNothing()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        ServiceResult<ClaimApprovalResult> result = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(2_000.01m, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.ApprovalAmountExceedsLimit, result.Error!.Code);
        Assert.Contains("estimated liability", result.Error.Detail);
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Approval_AboveTheClaimedAmount_Returns409_AndWritesNothing()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview, estimatedLiability: 3_000m);

        ServiceResult<ClaimApprovalResult> result = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(2_600m, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.ApprovalAmountExceedsLimit, result.Error!.Code);
        Assert.Contains("claimed amount", result.Error.Detail);
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Approval_WithoutAFinancialAssessment_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview, estimatedLiability: 0m);

        ServiceResult<ClaimApprovalResult> result = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(100m, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.FinancialAssessmentRequired, result.Error!.Code);
        await AssertUnchangedAsync(claim);
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted)]
    [InlineData(ClaimStatus.PendingInformation)]
    [InlineData(ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Settled)]
    public async Task Approval_OutsideUnderReview_Returns409(ClaimStatus status)
    {
        Claim claim = await InsertClaimAsync(status);

        ServiceResult<ClaimApprovalResult> result = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(1_000m, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.InvalidStatusTransition, result.Error!.Code);
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Approval_WithAStaleRowVersion_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);
        Assert.True((await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(1_900m, null, claim.RowVersion)))).Succeeded);

        ServiceResult<ClaimApprovalResult> stale = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(1_900m, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, stale.Error!.Code);
        Assert.Null((await ReadClaimAsync(claim.ClaimId)).ApprovedAmount);
    }

    [Fact]
    public async Task Approval_WhenHistoryInsertFails_RollsBackTheAmountAndStatus()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        var history = new ForeignKeyViolatingHistoryRepository(scope.ServiceProvider.GetRequiredService<IClaimHistoryRepository>());
        IUnitOfWork unitOfWork = TestUnitOfWork.Create(scope.ServiceProvider, history: history);

        await Assert.ThrowsAsync<SqlException>(() => FinancialService(unitOfWork).ApproveAsync(
            claim.ClaimId, Approval(2_000m, claim.RowVersion)));

        Assert.True(history.InsertAttempted);
        Assert.False(unitOfWork.HasActiveTransaction);
        await AssertUnchangedAsync(claim);
    }

    // ---------------------------------------------------------------- Payments

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Failed)]
    public async Task PendingOrFailedPayment_IsStored_ButDoesNotSettleAnything(PaymentStatus paymentStatus)
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(500m, paymentStatus, claim.RowVersion, "PAY-1")));

        Assert.True(result.Succeeded, result.Error?.Detail);
        RecordPaymentResult value = result.Value!;
        Assert.Equal(ClaimStatus.Approved, value.Status);
        Assert.Equal(0m, value.SettledAmount);
        Assert.Equal(2_000m, value.RemainingAmount);
        Assert.Equal(paymentStatus, value.Payment.PaymentStatus);
        Assert.Null(value.Payment.PaymentDate);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.Approved, stored.Status);
        // The payments are part of the claim, so the row version moves on even without a status change.
        Assert.NotEqual(claim.RowVersion, stored.RowVersion);
        Assert.Equal(stored.RowVersion, value.RowVersion);
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    [Fact]
    public async Task CompletedPayment_BelowTheApprovedAmount_MakesTheClaimPartiallySettled()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.PartiallyApproved, approvedAmount: 1_500m);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(600.25m, PaymentStatus.Completed, claim.RowVersion, " PAY-2026-0004 ")));

        Assert.True(result.Succeeded, result.Error?.Detail);
        RecordPaymentResult value = result.Value!;
        Assert.Equal(ClaimStatus.PartiallyApproved, value.PreviousStatus);
        Assert.Equal(ClaimStatus.PartiallySettled, value.Status);
        Assert.Equal(600.25m, value.SettledAmount);
        Assert.Equal(899.75m, value.RemainingAmount);
        Assert.Equal("PAY-2026-0004", value.Payment.PaymentReference);
        Assert.NotNull(value.Payment.PaymentDate);

        Assert.Equal((short)ClaimStatus.PartiallySettled, (await ReadClaimAsync(claim.ClaimId)).Status);
        StoredHistory entry = Assert.Single(await ReadHistoryAsync(claim.ClaimId));
        Assert.Equal(("PartiallyApproved", "PartiallySettled"), (entry.OldValue, entry.NewValue));
        Assert.Equal("Completed payment PAY-2026-0004 of 600.25; settled 600.25 of 1500.00.", entry.Reason);
    }

    [Fact]
    public async Task CompletedPayments_ReachingTheApprovedAmount_SettleTheClaim()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        ServiceResult<RecordPaymentResult> first = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(1_200m, PaymentStatus.Completed, claim.RowVersion)));
        ServiceResult<RecordPaymentResult> second = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(800m, PaymentStatus.Completed, first.Value!.RowVersion)));

        Assert.Equal(ClaimStatus.PartiallySettled, first.Value!.Status);
        Assert.True(second.Succeeded, second.Error?.Detail);
        Assert.Equal(ClaimStatus.Settled, second.Value!.Status);
        Assert.Equal(2_000m, second.Value.SettledAmount);
        Assert.Equal(0m, second.Value.RemainingAmount);

        Assert.Equal((short)ClaimStatus.Settled, (await ReadClaimAsync(claim.ClaimId)).Status);
        Assert.Equal(
            ["Approved->PartiallySettled", "PartiallySettled->Settled"],
            (await ReadHistoryAsync(claim.ClaimId)).Select(h => $"{h.OldValue}->{h.NewValue}").Order());
    }

    [Fact]
    public async Task CompletedPayment_InOneGo_SettlesAnApprovedClaim()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(2_000m, PaymentStatus.Completed, claim.RowVersion)));

        Assert.Equal(ClaimStatus.Settled, result.Value!.Status);
        Assert.Equal(0m, result.Value.RemainingAmount);
    }

    [Fact]
    public async Task CompletedPayment_TakingTheTotalAboveTheApprovedAmount_Returns409_AndWritesNothing()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        ServiceResult<RecordPaymentResult> first = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(1_500m, PaymentStatus.Completed, claim.RowVersion)));
        StoredClaim afterFirst = await ReadClaimAsync(claim.ClaimId);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(500.01m, PaymentStatus.Completed, first.Value!.RowVersion)));

        Assert.Equal(ServiceErrorCodes.PaymentLimitExceeded, result.Error!.Code);
        Assert.Contains("At most 500.00 remains", result.Error.Detail);
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal(afterFirst.RowVersion, stored.RowVersion);
        Assert.Equal((short)ClaimStatus.PartiallySettled, stored.Status);
    }

    [Fact]
    public async Task PendingPayment_AboveTheRemainingAmount_IsAccepted_BecauseOnlyCompletedPaymentsCount()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult paid = await RecordAsync(claim.ClaimId, 1_500m, PaymentStatus.Completed, claim.RowVersion);

        // 500 remains; a pending 2,000 is accepted because it does not count until it is completed.
        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(2_000m, PaymentStatus.Pending, paid.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal(1_500m, result.Value!.SettledAmount);
        Assert.Equal(500m, result.Value.RemainingAmount);
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Completed)]
    public async Task Payment_AboveTheApprovedAmount_Returns409_WhateverItsStatus_AndWritesNothing(PaymentStatus status)
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(2_000.01m, status, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.PaymentLimitExceeded, result.Error!.Code);
        Assert.Contains("above the approved amount (2000.00)", result.Error.Detail);
        Assert.Empty(await ReadPaymentsAsync(claim.ClaimId));
        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal(claim.RowVersion, stored.RowVersion);
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Failed)]
    public async Task Payment_EqualToTheApprovedAmount_IsAccepted(PaymentStatus status)
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(2_000m, status, claim.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal(0m, result.Value!.SettledAmount);
    }

    [Theory]
    [InlineData(ClaimStatus.Rejected, null)]
    [InlineData(ClaimStatus.Settled, 2_000.0)]
    [InlineData(ClaimStatus.Submitted, null)]
    [InlineData(ClaimStatus.UnderReview, null)]
    [InlineData(ClaimStatus.PendingInformation, null)]
    [InlineData(ClaimStatus.Approved, null)]
    public async Task Payment_AgainstAClaimThatCannotBePaid_Returns409_AndWritesNothing(ClaimStatus status, double? approved)
    {
        Claim claim = await InsertClaimAsync(status, approvedAmount: (decimal?)approved);

        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(100m, PaymentStatus.Pending, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.PaymentNotAllowed, result.Error!.Code);
        Assert.Empty(await ReadPaymentsAsync(claim.ClaimId));
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Payment_WithAStaleRowVersion_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        Assert.True((await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(100m, PaymentStatus.Pending, claim.RowVersion)))).Succeeded);

        ServiceResult<RecordPaymentResult> stale = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(100m, PaymentStatus.Completed, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, stale.Error!.Code);
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
    }

    [Fact]
    public async Task Payment_WhenHistoryInsertFails_RollsBackThePaymentAndTheStatus()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        var history = new ForeignKeyViolatingHistoryRepository(scope.ServiceProvider.GetRequiredService<IClaimHistoryRepository>());
        IUnitOfWork unitOfWork = TestUnitOfWork.Create(scope.ServiceProvider, history: history);

        await Assert.ThrowsAsync<SqlException>(() => PaymentService(unitOfWork).RecordPaymentAsync(
            claim.ClaimId, Payment(500m, PaymentStatus.Completed, claim.RowVersion)));

        Assert.True(history.InsertAttempted);
        Assert.False(unitOfWork.HasActiveTransaction);
        Assert.Empty(await ReadPaymentsAsync(claim.ClaimId));
        await AssertUnchangedAsync(claim);
    }

    [Fact]
    public async Task Payment_WaitsForTheClaimLock_AndChecksTheLimitAgainstPaymentsCommittedMeanwhile()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        // Another transaction holds the claim's update lock, as a concurrent payment request would.
        await using var holder = new SqlConnection(_database.ConnectionString);
        await holder.OpenAsync();
        await using var transaction = (SqlTransaction)await holder.BeginTransactionAsync();
        await holder.ExecuteAsync(
            "SELECT ClaimId FROM dbo.Claim WITH (UPDLOCK, ROWLOCK) WHERE ClaimId = @ClaimId;",
            new { claim.ClaimId },
            transaction);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        Task<ServiceResult<RecordPaymentResult>> payment = PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .RecordPaymentAsync(claim.ClaimId, Payment(500m, PaymentStatus.Completed, claim.RowVersion));

        Task first = await Task.WhenAny(payment, Task.Delay(TimeSpan.FromSeconds(1)));
        Assert.NotSame(payment, first);

        // The other transaction completes a payment of 1,800 (without touching the claim row, so the
        // waiting request's row version still matches) and commits, releasing the lock.
        await holder.ExecuteAsync(
            """
            INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate)
            VALUES (NEWID(), @ClaimId, 1800, 2, SYSUTCDATETIME());
            """,
            new { claim.ClaimId },
            transaction);
        await transaction.CommitAsync();

        // Read before the lock, the total would have been 0 and the payment accepted (2,300 > 2,000).
        ServiceResult<RecordPaymentResult> result = await payment;
        Assert.Equal(ServiceErrorCodes.PaymentLimitExceeded, result.Error!.Code);
        Assert.Equal(1_800m, await ReadCompletedTotalAsync(claim.ClaimId));
    }

    [Fact]
    public async Task ConcurrentPayments_ForTheSameClaim_NeverExceedTheApprovedAmount()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        // Five requests of 1,200 against 2,000, all sent with the same row version at the same time.
        ServiceResult<RecordPaymentResult>[] results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(async () =>
        {
            await using AsyncServiceScope scope = _provider.CreateAsyncScope();
            return await PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
                .RecordPaymentAsync(claim.ClaimId, Payment(1_200m, PaymentStatus.Completed, claim.RowVersion));
        })));

        Assert.Single(results, r => r.Succeeded);
        Assert.All(results.Where(r => !r.Succeeded), r => Assert.Equal(ServiceResultStatus.Conflict, r.Status));
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
        Assert.Equal(1_200m, await ReadCompletedTotalAsync(claim.ClaimId));
    }

    // ---------------------------------------------------------------- Payment idempotency

    [Fact]
    public async Task Retry_WithTheSameKeyAndPayload_ReturnsTheOriginalResult_WithoutANewPayment()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentRequest request = Payment(500m, PaymentStatus.Completed, claim.RowVersion, "PAY-EXT-1");

        ServiceResult<RecordPaymentResult> first = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, request, "key-1"));
        // The retry carries the original (now stale) row version, as a client retrying after a timeout would.
        ServiceResult<RecordPaymentResult> retry = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(500m, PaymentStatus.Completed, claim.RowVersion, "  PAY-EXT-1 "), "key-1"));

        Assert.True(first.Succeeded, first.Error?.Detail);
        Assert.False(first.Value!.Replayed);
        Assert.True(retry.Succeeded, retry.Error?.Detail);
        Assert.True(retry.Value!.Replayed);
        Assert.Equal(first.Value.Payment.PaymentId, retry.Value.Payment.PaymentId);
        Assert.Equal(first.Value.Payment.CreatedOn, retry.Value.Payment.CreatedOn);
        Assert.Equal(first.Value.RowVersion, retry.Value.RowVersion);
        Assert.Equal((ClaimStatus.PartiallySettled, 500m, 1_500m), (retry.Value.Status, retry.Value.SettledAmount, retry.Value.RemainingAmount));

        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
        Assert.Equal(500m, await ReadCompletedTotalAsync(claim.ClaimId));
        Assert.Single(await ReadHistoryAsync(claim.ClaimId));
        Assert.Equal(first.Value.RowVersion, (await ReadClaimAsync(claim.ClaimId)).RowVersion);
        Assert.Single(await ReadIdempotencyKeysAsync(claim.ClaimId));
    }

    [Fact]
    public async Task Retry_AfterLaterPayments_StillReturnsTheOriginalSnapshot()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        ServiceResult<RecordPaymentResult> first = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(500m, PaymentStatus.Completed, claim.RowVersion), "key-1"));
        Assert.True((await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(1_500m, PaymentStatus.Completed, first.Value!.RowVersion), "key-2"))).Succeeded);

        ServiceResult<RecordPaymentResult> retry = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(500m, PaymentStatus.Completed, claim.RowVersion), "key-1"));

        // The original response, not the claim's current position (Settled, 2,000 paid).
        Assert.True(retry.Value!.Replayed);
        Assert.Equal((ClaimStatus.PartiallySettled, 500m), (retry.Value.Status, retry.Value.SettledAmount));
        Assert.Equal(2, (await ReadPaymentsAsync(claim.ClaimId)).Count);
        Assert.Equal((short)ClaimStatus.Settled, (await ReadClaimAsync(claim.ClaimId)).Status);
    }

    [Theory]
    [InlineData(600.0, PaymentStatus.Completed, "PAY-1")]
    [InlineData(500.0, PaymentStatus.Pending, "PAY-1")]
    [InlineData(500.0, PaymentStatus.Completed, "PAY-2")]
    [InlineData(500.0, PaymentStatus.Completed, null)]
    public async Task SameKey_WithADifferentPayload_Returns409_AndRecordsNothing(
        double amount, PaymentStatus status, string? reference)
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        ServiceResult<RecordPaymentResult> first = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(500m, PaymentStatus.Completed, claim.RowVersion, "PAY-1"), "key-1"));

        // Even with the current row version, the key cannot be used for another payment.
        ServiceResult<RecordPaymentResult> reused = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment((decimal)amount, status, first.Value!.RowVersion, reference), "key-1"));

        Assert.Equal(ServiceResultStatus.Conflict, reused.Status);
        Assert.Equal(ServiceErrorCodes.IdempotencyKeyReused, reused.Error!.Code);
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
        Assert.Equal(first.Value!.RowVersion, (await ReadClaimAsync(claim.ClaimId)).RowVersion);
    }

    [Fact]
    public async Task FailedRequest_DoesNotStoreTheKey_SoItCanBeRetriedWithTheSameKey()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        Assert.True((await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(100m, PaymentStatus.Pending, claim.RowVersion)))).Succeeded);

        ServiceResult<RecordPaymentResult> stale = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(300m, PaymentStatus.Completed, claim.RowVersion), "key-1"));
        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, stale.Error!.Code);
        Assert.Empty(await ReadIdempotencyKeysAsync(claim.ClaimId));

        byte[] current = (await ReadClaimAsync(claim.ClaimId)).RowVersion;
        ServiceResult<RecordPaymentResult> retried = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(300m, PaymentStatus.Completed, current), "key-1"));

        Assert.True(retried.Succeeded, retried.Error?.Detail);
        Assert.False(retried.Value!.Replayed);
        Assert.Equal(2, (await ReadPaymentsAsync(claim.ClaimId)).Count);
        Assert.Single(await ReadIdempotencyKeysAsync(claim.ClaimId));
    }

    [Fact]
    public async Task ConcurrentRequests_WithTheSameKey_CreateExactlyOnePayment()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        // Five identical requests (well within the approved amount) sent at the same time with one key.
        ServiceResult<RecordPaymentResult>[] results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(async () =>
        {
            await using AsyncServiceScope scope = _provider.CreateAsyncScope();
            return await PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
                .RecordPaymentAsync(claim.ClaimId, Payment(300m, PaymentStatus.Completed, claim.RowVersion), "same-key");
        })));

        Assert.All(results, r => Assert.True(r.Succeeded, r.Error?.Detail));
        Assert.Single(results, r => !r.Value!.Replayed);
        Assert.Single(results.Select(r => r.Value!.Payment.PaymentId).Distinct());
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
        Assert.Equal(300m, await ReadCompletedTotalAsync(claim.ClaimId));
        Assert.Single(await ReadIdempotencyKeysAsync(claim.ClaimId));
    }

    [Fact]
    public async Task ARequestWithTheSameKey_WaitsForTheClaimLock_ThenReplaysTheCommittedPayment()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        // Another transaction holds the claim's update lock and records the payment for "key-1" meanwhile,
        // as a first, still-running request with the same key would.
        await using var holder = new SqlConnection(_database.ConnectionString);
        await holder.OpenAsync();
        await using var transaction = (SqlTransaction)await holder.BeginTransactionAsync();
        await holder.ExecuteAsync(
            "SELECT ClaimId FROM dbo.Claim WITH (UPDLOCK, ROWLOCK) WHERE ClaimId = @ClaimId;", new { claim.ClaimId }, transaction);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        Task<ServiceResult<RecordPaymentResult>> retry = PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .RecordPaymentAsync(claim.ClaimId, Payment(300m, PaymentStatus.Completed, claim.RowVersion), "key-1");

        Task first = await Task.WhenAny(retry, Task.Delay(TimeSpan.FromSeconds(1)));
        Assert.NotSame(retry, first);

        var paymentId = Guid.NewGuid();
        await holder.ExecuteAsync(
            """
            INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate)
            VALUES (@PaymentId, @ClaimId, 300, 2, SYSUTCDATETIME());
            INSERT INTO dbo.ClaimPaymentIdempotency (ClaimId, IdempotencyKey, PaymentId, ResponseJson)
            VALUES (@ClaimId, N'key-1', @PaymentId, @ResponseJson);
            """,
            new
            {
                claim.ClaimId,
                PaymentId = paymentId,
                ResponseJson = System.Text.Json.JsonSerializer.Serialize(new RecordPaymentResult
                {
                    ClaimId = claim.ClaimId,
                    Payment = new ClaimPaymentItem { PaymentId = paymentId, Amount = 300m, PaymentStatus = PaymentStatus.Completed },
                    Status = ClaimStatus.PartiallySettled,
                    SettledAmount = 300m
                })
            },
            transaction);
        await transaction.CommitAsync();

        ServiceResult<RecordPaymentResult> result = await retry;
        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.True(result.Value!.Replayed);
        Assert.Equal(paymentId, result.Value.Payment.PaymentId);
        Assert.Single(await ReadPaymentsAsync(claim.ClaimId));
    }

    [Fact]
    public async Task Keys_AreScopedToTheClaim_AndCaseSensitive()
    {
        Claim first = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        Claim second = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);

        ServiceResult<RecordPaymentResult> a = await WithPayments(service => service.RecordPaymentAsync(
            first.ClaimId, Payment(100m, PaymentStatus.Completed, first.RowVersion), "Key-A"));
        ServiceResult<RecordPaymentResult> otherClaim = await WithPayments(service => service.RecordPaymentAsync(
            second.ClaimId, Payment(100m, PaymentStatus.Completed, second.RowVersion), "Key-A"));
        ServiceResult<RecordPaymentResult> otherCase = await WithPayments(service => service.RecordPaymentAsync(
            first.ClaimId, Payment(100m, PaymentStatus.Completed, a.Value!.RowVersion), "key-a"));

        Assert.False(otherClaim.Value!.Replayed);
        Assert.False(otherCase.Value!.Replayed);
        Assert.Equal(2, (await ReadPaymentsAsync(first.ClaimId)).Count);
        Assert.Single(await ReadPaymentsAsync(second.ClaimId));
    }

    [Fact]
    public async Task Database_RejectsASecondRecordForTheSameClaimAndKey()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        ServiceResult<RecordPaymentResult> paid = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(100m, PaymentStatus.Completed, claim.RowVersion), "key-1"));
        ServiceResult<RecordPaymentResult> other = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(100m, PaymentStatus.Completed, paid.Value!.RowVersion)));

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IClaimPaymentRepository payments = scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ClaimPayments;

        // Bypassing the service (and its lock), the primary key still allows only one payment per key.
        SqlException duplicate = await Assert.ThrowsAsync<SqlException>(() => payments.CreateIdempotencyAsync(new ClaimPaymentIdempotency
        {
            ClaimId = claim.ClaimId,
            IdempotencyKey = "key-1",
            PaymentId = other.Value!.Payment.PaymentId,
            ResponseJson = "{}"
        }));

        Assert.Equal(2627, duplicate.Number);
        Assert.Single(await ReadIdempotencyKeysAsync(claim.ClaimId));
    }

    // ---------------------------------------------------------------- Payment status changes

    [Fact]
    public async Task CompletingAPendingPayment_SettlesItsAmount_AndRecordsBothChanges()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 500m, PaymentStatus.Pending, claim.RowVersion, "PAY-PENDING");

        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, pending.Payment.PaymentId, StatusChange(PaymentStatus.Completed, pending.RowVersion, "BANK-77", "Bank confirmed")));

        Assert.True(result.Succeeded, result.Error?.Detail);
        PaymentStatusUpdateResult value = result.Value!;
        Assert.Equal((PaymentStatus.Pending, PaymentStatus.Completed), (value.PreviousPaymentStatus, value.Payment.PaymentStatus));
        Assert.Equal((ClaimStatus.Approved, ClaimStatus.PartiallySettled), (value.PreviousStatus, value.Status));
        Assert.Equal((2_000m, 500m, 1_500m), (value.ApprovedAmount, value.SettledAmount, value.RemainingAmount));
        Assert.NotNull(value.Payment.PaymentDate);
        Assert.Equal("BANK-77", value.Payment.PaymentReference);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.PartiallySettled, stored.Status);
        Assert.Equal(stored.RowVersion, value.RowVersion);
        Assert.Equal(500m, await ReadCompletedTotalAsync(claim.ClaimId));

        IReadOnlyList<StoredHistory> history = await ReadHistoryAsync(claim.ClaimId);
        StoredHistory paymentEntry = Assert.Single(history, h => h.FieldName == (short)ClaimHistoryField.PaymentStatus);
        Assert.Equal(("Pending", "Completed"), (paymentEntry.OldValue, paymentEntry.NewValue));
        Assert.Contains("BANK-77", paymentEntry.Reason);
        Assert.EndsWith("Bank confirmed", paymentEntry.Reason);
        StoredHistory statusEntry = Assert.Single(history, h => h.FieldName == (short)ClaimHistoryField.Status);
        Assert.Equal(("Approved", "PartiallySettled"), (statusEntry.OldValue, statusEntry.NewValue));
    }

    [Fact]
    public async Task CompletingThePendingRemainder_SettlesTheClaim()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult paid = await RecordAsync(claim.ClaimId, 1_200m, PaymentStatus.Completed, claim.RowVersion);
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 800m, PaymentStatus.Pending, paid.RowVersion);

        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, pending.Payment.PaymentId, StatusChange(PaymentStatus.Completed, pending.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal((ClaimStatus.PartiallySettled, ClaimStatus.Settled), (result.Value!.PreviousStatus, result.Value.Status));
        Assert.Equal((2_000m, 0m), (result.Value.SettledAmount, result.Value.RemainingAmount));
        // Omitted reference: the stored one (none) is kept.
        Assert.Null(result.Value.Payment.PaymentReference);
        Assert.Equal((short)ClaimStatus.Settled, (await ReadClaimAsync(claim.ClaimId)).Status);
    }

    [Fact]
    public async Task FailingAPendingPayment_ChangesNoSettlement_ButIsRecorded()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 500m, PaymentStatus.Pending, claim.RowVersion, "PAY-9");

        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, pending.Payment.PaymentId, StatusChange(PaymentStatus.Failed, pending.RowVersion)));

        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal((ClaimStatus.Approved, ClaimStatus.Approved), (result.Value!.PreviousStatus, result.Value.Status));
        Assert.Equal((0m, 2_000m), (result.Value.SettledAmount, result.Value.RemainingAmount));
        Assert.Null(result.Value.Payment.PaymentDate);
        Assert.Equal("PAY-9", result.Value.Payment.PaymentReference);

        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.NotEqual(pending.RowVersion, stored.RowVersion);
        StoredHistory entry = Assert.Single(await ReadHistoryAsync(claim.ClaimId));
        Assert.Equal(((short)ClaimHistoryField.PaymentStatus, "Pending", "Failed"), (entry.FieldName, entry.OldValue, entry.NewValue));
    }

    [Theory]
    [InlineData(PaymentStatus.Completed, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Completed, PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Failed)]
    public async Task TerminalPayment_CannotChange_Returns409(PaymentStatus current, PaymentStatus requested)
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult payment = await RecordAsync(claim.ClaimId, 500m, current, claim.RowVersion);
        int historyBefore = (await ReadHistoryAsync(claim.ClaimId)).Count;

        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, payment.Payment.PaymentId, StatusChange(requested, payment.RowVersion)));

        Assert.Equal(ServiceErrorCodes.InvalidPaymentStatusTransition, result.Error!.Code);
        Assert.Equal(payment.RowVersion, (await ReadClaimAsync(claim.ClaimId)).RowVersion);
        Assert.Equal(historyBefore, (await ReadHistoryAsync(claim.ClaimId)).Count);
        Assert.Equal((short)current, await ReadPaymentStatusAsync(payment.Payment.PaymentId));
    }

    [Fact]
    public async Task ChangingAPaymentBackToPending_IsRejectedBeforeAnyDatabaseWork()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult payment = await RecordAsync(claim.ClaimId, 500m, PaymentStatus.Completed, claim.RowVersion);

        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, payment.Payment.PaymentId, StatusChange(PaymentStatus.Pending, payment.RowVersion)));

        Assert.Equal(ServiceResultStatus.Invalid, result.Status);
        Assert.Contains("PaymentStatus", result.ValidationErrors.Keys);
        Assert.Equal((short)PaymentStatus.Completed, await ReadPaymentStatusAsync(payment.Payment.PaymentId));
    }

    [Fact]
    public async Task CompletingAPendingPayment_AboveWhatRemains_Returns409_AndLeavesItPending()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        // Pending payments are not limited when recorded: 1,500 pending, then 1,000 completed.
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 1_500m, PaymentStatus.Pending, claim.RowVersion);
        RecordPaymentResult paid = await RecordAsync(claim.ClaimId, 1_000m, PaymentStatus.Completed, pending.RowVersion);

        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, pending.Payment.PaymentId, StatusChange(PaymentStatus.Completed, paid.RowVersion)));

        Assert.Equal(ServiceErrorCodes.PaymentLimitExceeded, result.Error!.Code);
        Assert.Equal((short)PaymentStatus.Pending, await ReadPaymentStatusAsync(pending.Payment.PaymentId));
        Assert.Equal(1_000m, await ReadCompletedTotalAsync(claim.ClaimId));
        Assert.Equal(paid.RowVersion, (await ReadClaimAsync(claim.ClaimId)).RowVersion);
    }

    [Fact]
    public async Task PaymentOfAnotherClaim_OrAMissingClaim_Returns404()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        Claim other = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult otherPayment = await RecordAsync(other.ClaimId, 100m, PaymentStatus.Pending, other.RowVersion);

        ServiceResult<PaymentStatusUpdateResult> wrongClaim = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, otherPayment.Payment.PaymentId, StatusChange(PaymentStatus.Completed, claim.RowVersion)));
        ServiceResult<PaymentStatusUpdateResult> missingPayment = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, Guid.NewGuid(), StatusChange(PaymentStatus.Completed, claim.RowVersion)));
        ServiceResult<PaymentStatusUpdateResult> missingClaim = await WithPayments(service => service.UpdatePaymentStatusAsync(
            Guid.NewGuid(), otherPayment.Payment.PaymentId, StatusChange(PaymentStatus.Completed, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.PaymentNotFound, wrongClaim.Error!.Code);
        Assert.Equal(ServiceErrorCodes.PaymentNotFound, missingPayment.Error!.Code);
        Assert.Equal((ServiceResultStatus.NotFound, ServiceErrorCodes.ClaimNotFound), (missingClaim.Status, missingClaim.Error!.Code));
        Assert.Equal((short)PaymentStatus.Pending, await ReadPaymentStatusAsync(otherPayment.Payment.PaymentId));
    }

    [Fact]
    public async Task PaymentStatusChange_WithAStaleRowVersion_Returns409()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 500m, PaymentStatus.Pending, claim.RowVersion);

        // claim.RowVersion is the version before the payment was recorded.
        ServiceResult<PaymentStatusUpdateResult> result = await WithPayments(service => service.UpdatePaymentStatusAsync(
            claim.ClaimId, pending.Payment.PaymentId, StatusChange(PaymentStatus.Completed, claim.RowVersion)));

        Assert.Equal(ServiceErrorCodes.ConcurrencyConflict, result.Error!.Code);
        Assert.Equal((short)PaymentStatus.Pending, await ReadPaymentStatusAsync(pending.Payment.PaymentId));
    }

    [Fact]
    public async Task PaymentStatusChange_WhenHistoryInsertFails_RollsBackThePaymentAndTheClaim()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 500m, PaymentStatus.Pending, claim.RowVersion);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        var history = new ForeignKeyViolatingHistoryRepository(scope.ServiceProvider.GetRequiredService<IClaimHistoryRepository>());
        IUnitOfWork unitOfWork = TestUnitOfWork.Create(scope.ServiceProvider, history: history);

        await Assert.ThrowsAsync<SqlException>(() => PaymentService(unitOfWork).UpdatePaymentStatusAsync(
            claim.ClaimId, pending.Payment.PaymentId, StatusChange(PaymentStatus.Completed, pending.RowVersion)));

        Assert.True(history.InsertAttempted);
        Assert.False(unitOfWork.HasActiveTransaction);
        Assert.Equal((short)PaymentStatus.Pending, await ReadPaymentStatusAsync(pending.Payment.PaymentId));
        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal((short)ClaimStatus.Approved, stored.Status);
        Assert.Equal(pending.RowVersion, stored.RowVersion);
        Assert.Equal(0m, await ReadCompletedTotalAsync(claim.ClaimId));
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    [Fact]
    public async Task ConcurrentCompletions_OfDifferentPendingPayments_NeverExceedTheApprovedAmount()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult first = await RecordAsync(claim.ClaimId, 1_200m, PaymentStatus.Pending, claim.RowVersion);
        RecordPaymentResult second = await RecordAsync(claim.ClaimId, 1_200m, PaymentStatus.Pending, first.RowVersion);

        // Both completions sent at the same time with the same (current) row version; together they would be 2,400.
        ServiceResult<PaymentStatusUpdateResult>[] results = await Task.WhenAll(
            new[] { first.Payment.PaymentId, second.Payment.PaymentId }.Select(paymentId => Task.Run(async () =>
            {
                await using AsyncServiceScope scope = _provider.CreateAsyncScope();
                return await PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()).UpdatePaymentStatusAsync(
                    claim.ClaimId, paymentId, StatusChange(PaymentStatus.Completed, second.RowVersion));
            })));

        Assert.Single(results, r => r.Succeeded);
        Assert.Single(results, r => r.Status == ServiceResultStatus.Conflict);
        Assert.Equal(1_200m, await ReadCompletedTotalAsync(claim.ClaimId));
        Assert.Equal((short)ClaimStatus.PartiallySettled, (await ReadClaimAsync(claim.ClaimId)).Status);
    }

    [Fact]
    public async Task ConcurrentChanges_OfTheSamePayment_ApplyExactlyOnce()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        RecordPaymentResult pending = await RecordAsync(claim.ClaimId, 500m, PaymentStatus.Pending, claim.RowVersion);

        // One client completes the payment while another fails it, both from the same claim version.
        ServiceResult<PaymentStatusUpdateResult>[] results = await Task.WhenAll(
            new[] { PaymentStatus.Completed, PaymentStatus.Failed, PaymentStatus.Completed }.Select(status => Task.Run(async () =>
            {
                await using AsyncServiceScope scope = _provider.CreateAsyncScope();
                return await PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()).UpdatePaymentStatusAsync(
                    claim.ClaimId, pending.Payment.PaymentId, StatusChange(status, pending.RowVersion));
            })));

        ServiceResult<PaymentStatusUpdateResult> winner = Assert.Single(results, r => r.Succeeded);
        Assert.All(results.Where(r => !r.Succeeded), r => Assert.Equal(ServiceResultStatus.Conflict, r.Status));
        Assert.Equal((short)winner.Value!.Payment.PaymentStatus, await ReadPaymentStatusAsync(pending.Payment.PaymentId));
        Assert.Single(await ReadHistoryAsync(claim.ClaimId), h => h.FieldName == (short)ClaimHistoryField.PaymentStatus);
    }

    [Fact]
    public async Task GetByIdForUpdate_OutsideATransaction_Throws()
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IClaimRepository claims = scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims;

        await Assert.ThrowsAsync<InvalidOperationException>(() => claims.GetByIdForUpdateAsync(Guid.NewGuid()));
    }

    // ---------------------------------------------------------------- Payment and history reads

    [Fact]
    public async Task PaymentHistory_IsNewestFirst_AndCountsOnlyCompletedPayments()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.Approved, approvedAmount: 2_000m);
        byte[] rowVersion = claim.RowVersion;

        foreach ((decimal amount, PaymentStatus status) in new[]
                 {
                     (300m, PaymentStatus.Pending),
                     (500m, PaymentStatus.Completed),
                     (100m, PaymentStatus.Failed),
                     (700m, PaymentStatus.Completed)
                 })
        {
            ServiceResult<RecordPaymentResult> recorded = await WithPayments(service => service.RecordPaymentAsync(
                claim.ClaimId, Payment(amount, status, rowVersion)));
            Assert.True(recorded.Succeeded, recorded.Error?.Detail);
            rowVersion = recorded.Value!.RowVersion;
        }

        ServiceResult<ClaimPaymentHistory> result = await WithPayments(service => service.GetPaymentsAsync(claim.ClaimId));

        Assert.True(result.Succeeded);
        ClaimPaymentHistory history = result.Value!;
        Assert.Equal(2_000m, history.ApprovedAmount);
        Assert.Equal(1_200m, history.SettledAmount);
        Assert.Equal(800m, history.RemainingAmount);
        Assert.Equal([700m, 100m, 500m, 300m], history.Payments.Select(p => p.Amount));
    }

    [Fact]
    public async Task ClaimHistory_IsNewestFirst_AcrossAssessmentApprovalAndPayment()
    {
        Claim claim = await InsertClaimAsync(ClaimStatus.UnderReview);

        ServiceResult<ClaimFinancialAssessmentResult> assessed = await WithFinancial(service => service.UpdateAssessmentAsync(
            claim.ClaimId, Assessment(1_800m, 1_850.40m, claim.RowVersion)));
        ServiceResult<ClaimApprovalResult> approved = await WithFinancial(service => service.ApproveAsync(
            claim.ClaimId, Approval(1_800m, assessed.Value!.RowVersion)));
        ServiceResult<RecordPaymentResult> paid = await WithPayments(service => service.RecordPaymentAsync(
            claim.ClaimId, Payment(1_800m, PaymentStatus.Completed, approved.Value!.RowVersion)));
        Assert.True(paid.Succeeded, paid.Error?.Detail);

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        ServiceResult<IReadOnlyList<ClaimHistoryItem>> result =
            await new ClaimDetailsService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()).GetHistoryAsync(claim.ClaimId);

        Assert.True(result.Succeeded);
        IReadOnlyList<ClaimHistoryItem> history = result.Value!;
        Assert.Equal(4, history.Count);
        Assert.Equal(("Approved", "Settled"), (history[0].OldValue, history[0].NewValue));
        Assert.Equal(
            [ClaimHistoryField.Status, ClaimHistoryField.ApprovedAmount],
            history.Skip(1).Take(2).Select(h => h.FieldName).Order());
        Assert.Equal(ClaimHistoryField.EstimatedLiability, history[3].FieldName);
        Assert.All(history, h => Assert.Equal(_parties.AdjusterId, h.ActionTakenBy));
    }

    [Fact]
    public async Task PaymentAndClaimHistory_ForAMissingClaim_ReturnNotFound()
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        IUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        Assert.Equal(ServiceResultStatus.NotFound, (await PaymentService(unitOfWork).GetPaymentsAsync(Guid.NewGuid())).Status);
        Assert.Equal(ServiceResultStatus.NotFound, (await new ClaimDetailsService(unitOfWork).GetHistoryAsync(Guid.NewGuid())).Status);
    }

    // ---------------------------------------------------------------- Helpers

    private ClaimFinancialService FinancialService(IUnitOfWork unitOfWork) => new(
        unitOfWork,
        new TestUserContext(_parties.AdjusterId),
        new UpdateFinancialAssessmentRequestValidator(),
        new ApproveClaimRequestValidator());

    private ClaimPaymentService PaymentService(IUnitOfWork unitOfWork) =>
        new(unitOfWork, new TestUserContext(_parties.AdjusterId), new RecordPaymentRequestValidator(), new UpdatePaymentStatusRequestValidator());

    /// <summary>Runs one call in its own request scope, as the API would.</summary>
    private async Task<T> WithFinancial<T>(Func<ClaimFinancialService, Task<T>> call)
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        return await call(FinancialService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()));
    }

    private async Task<T> WithPayments<T>(Func<ClaimPaymentService, Task<T>> call)
    {
        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        return await call(PaymentService(scope.ServiceProvider.GetRequiredService<IUnitOfWork>()));
    }

    private async Task<RecordPaymentResult> RecordAsync(
        Guid claimId, decimal amount, PaymentStatus status, byte[] rowVersion, string? reference = null)
    {
        ServiceResult<RecordPaymentResult> result = await WithPayments(service => service.RecordPaymentAsync(
            claimId, Payment(amount, status, rowVersion, reference)));
        Assert.True(result.Succeeded, result.Error?.Detail);
        return result.Value!;
    }

    private static UpdatePaymentStatusRequest StatusChange(
        PaymentStatus status, byte[] rowVersion, string? reference = null, string? reason = null) => new()
    {
        PaymentStatus = status,
        PaymentReference = reference,
        Reason = reason,
        RowVersion = rowVersion.ToArray()
    };

    private static UpdateFinancialAssessmentRequest Assessment(decimal liability, decimal? repairer, byte[] rowVersion) => new()
    {
        EstimatedLiability = liability,
        RepairerEstimateAmount = repairer,
        RowVersion = rowVersion.ToArray()
    };

    private static ApproveClaimRequest Approval(decimal amount, byte[] rowVersion, string? reason = null) => new()
    {
        ApprovedAmount = amount,
        Reason = reason,
        RowVersion = rowVersion.ToArray()
    };

    private static RecordPaymentRequest Payment(decimal amount, PaymentStatus status, byte[] rowVersion, string? reference = null) => new()
    {
        Amount = amount,
        PaymentStatus = status,
        PaymentReference = reference,
        RowVersion = rowVersion.ToArray()
    };

    /// <summary>Inserts a committed claim (claimed 2,500.75; repairer estimate 1,850.40).</summary>
    private async Task<Claim> InsertClaimAsync(
        ClaimStatus status,
        decimal? approvedAmount = null,
        decimal estimatedLiability = 2_000m)
    {
        Claim claim = _parties.NewClaim(estimatedLiability: estimatedLiability, approvedAmount: approvedAmount);
        claim.Status = status;

        await using AsyncServiceScope scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Claims.CreateAsync(claim);
        return claim;
    }

    /// <summary>The claim row and its history are exactly as inserted.</summary>
    private async Task AssertUnchangedAsync(Claim claim)
    {
        StoredClaim stored = await ReadClaimAsync(claim.ClaimId);
        Assert.Equal(claim.RowVersion, stored.RowVersion);
        Assert.Equal((short)claim.Status, stored.Status);
        Assert.Equal(claim.ApprovedAmount, stored.ApprovedAmount);
        Assert.Equal(claim.EstimatedLiability, stored.EstimatedLiability);
        Assert.Null(stored.UpdatedOn);
        Assert.Empty(await ReadHistoryAsync(claim.ClaimId));
    }

    private async Task<StoredClaim> ReadClaimAsync(Guid claimId) => Assert.Single(await _database.QueryAsync<StoredClaim>(
        """
        SELECT Status, EstimatedLiability, ApprovedAmount, RepairerEstimateAmount, UpdatedOn, RowVersion
        FROM dbo.Claim WHERE ClaimId = @ClaimId;
        """,
        new { ClaimId = claimId }));

    private Task<IReadOnlyList<StoredHistory>> ReadHistoryAsync(Guid claimId) => _database.QueryAsync<StoredHistory>(
        "SELECT FieldName, OldValue, NewValue, Reason, ActionTakenBy FROM dbo.ClaimHistory WHERE ClaimId = @ClaimId;",
        new { ClaimId = claimId });

    private Task<IReadOnlyList<decimal>> ReadPaymentsAsync(Guid claimId) => _database.QueryAsync<decimal>(
        "SELECT Amount FROM dbo.ClaimPayment WHERE ClaimId = @ClaimId;",
        new { ClaimId = claimId });

    private async Task<short> ReadPaymentStatusAsync(Guid paymentId) => Assert.Single(await _database.QueryAsync<short>(
        "SELECT PaymentStatus FROM dbo.ClaimPayment WHERE PaymentId = @PaymentId;",
        new { PaymentId = paymentId }));

    private Task<IReadOnlyList<string>> ReadIdempotencyKeysAsync(Guid claimId) => _database.QueryAsync<string>(
        "SELECT IdempotencyKey FROM dbo.ClaimPaymentIdempotency WHERE ClaimId = @ClaimId;",
        new { ClaimId = claimId });

    private async Task<decimal> ReadCompletedTotalAsync(Guid claimId) => Assert.Single(await _database.QueryAsync<decimal>(
        "SELECT ISNULL(SUM(Amount), 0) FROM dbo.ClaimPayment WHERE ClaimId = @ClaimId AND PaymentStatus = 2;",
        new { ClaimId = claimId }));

    private sealed class StoredClaim
    {
        public short Status { get; set; }

        public decimal EstimatedLiability { get; set; }

        public decimal? ApprovedAmount { get; set; }

        public decimal? RepairerEstimateAmount { get; set; }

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
}
