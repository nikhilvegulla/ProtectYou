using System.Globalization;
using System.Text.Json;
using ProtectYou.Application.Common;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Errors;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Mappings;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Services;

public sealed class ClaimPaymentService : IClaimPaymentService
{
    // Internal storage format of the response snapshot; it is only ever read back by this class.
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.General);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IUserContext _userContext;
    private readonly RecordPaymentRequestValidator _validator;
    private readonly UpdatePaymentStatusRequestValidator _statusValidator;

    public ClaimPaymentService(
        IUnitOfWork unitOfWork,
        IUserContext userContext,
        RecordPaymentRequestValidator validator,
        UpdatePaymentStatusRequestValidator statusValidator)
    {
        _unitOfWork = unitOfWork;
        _userContext = userContext;
        _validator = validator;
        _statusValidator = statusValidator;
    }

    public async Task<ServiceResult<RecordPaymentResult>> RecordPaymentAsync(
        Guid claimId,
        RecordPaymentRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? actingUserId = _userContext.UserId;
        IReadOnlyDictionary<string, string[]> errors = _validator.Validate(claimId, request, actingUserId, idempotencyKey);

        if (errors.Count > 0)
        {
            return ServiceResult<RecordPaymentResult>.Invalid(errors);
        }

        if (!await ActingAdjuster.IsValidAsync(_unitOfWork, actingUserId!.Value, cancellationToken))
        {
            return ActingAdjuster.Invalid<RecordPaymentResult>();
        }

        return await _unitOfWork.ExecuteInTransactionAsync(
            () => RecordInTransactionAsync(claimId, request, idempotencyKey, actingUserId.Value, cancellationToken),
            cancellationToken);
    }

    public async Task<ServiceResult<PaymentStatusUpdateResult>> UpdatePaymentStatusAsync(
        Guid claimId,
        Guid paymentId,
        UpdatePaymentStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? actingUserId = _userContext.UserId;
        IReadOnlyDictionary<string, string[]> errors = _statusValidator.Validate(claimId, paymentId, request, actingUserId);

        if (errors.Count > 0)
        {
            return ServiceResult<PaymentStatusUpdateResult>.Invalid(errors);
        }

        if (!await ActingAdjuster.IsValidAsync(_unitOfWork, actingUserId!.Value, cancellationToken))
        {
            return ActingAdjuster.Invalid<PaymentStatusUpdateResult>();
        }

        return await _unitOfWork.ExecuteInTransactionAsync(
            () => UpdateStatusInTransactionAsync(claimId, paymentId, request, actingUserId.Value, cancellationToken),
            cancellationToken);
    }

    public async Task<ServiceResult<ClaimPaymentHistory>> GetPaymentsAsync(
        Guid claimId,
        CancellationToken cancellationToken = default)
    {
        if (claimId == Guid.Empty)
        {
            return ServiceResult<ClaimPaymentHistory>.Invalid("ClaimId", "ClaimId must not be an empty GUID.");
        }

        Claim? claim = await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<ClaimPaymentHistory>.NotFound(ClaimErrors.NotFound(claimId));
        }

        IReadOnlyList<ClaimPayment> payments = await _unitOfWork.ClaimPayments.GetByClaimIdAsync(claimId, cancellationToken);
        decimal settledAmount = ClaimSettlement.CalculateSettledAmount(payments);

        return ServiceResult<ClaimPaymentHistory>.Success(new ClaimPaymentHistory
        {
            ClaimId = claimId,
            ApprovedAmount = claim.ApprovedAmount,
            SettledAmount = settledAmount,
            RemainingAmount = ClaimSettlement.CalculateRemainingAmount(claim.ApprovedAmount, settledAmount),
            // The repository returns payments oldest first (by CreatedOn); the history shows the latest first.
            Payments = payments.Reverse().Select(ClaimMappings.ToPaymentItem).ToList()
        });
    }

    /// <summary>
    /// Every step runs in one transaction, after the claim row has been locked: validate the claim and its
    /// approval, read the completed total, check the limit, insert the payment, recalculate the settlement,
    /// update the claim and record history. With an idempotency key, the key is checked first (under the same
    /// lock) and stored with the payment and its response.
    /// </summary>
    private async Task<ServiceResult<RecordPaymentResult>> RecordInTransactionAsync(
        Guid claimId,
        RecordPaymentRequest request,
        string? idempotencyKey,
        Guid actingUserId,
        CancellationToken cancellationToken)
    {
        // The update lock is held until the transaction ends. A second payment for the same claim waits here,
        // so it reads the completed total only after this one has committed or rolled back. The row version
        // alone would not prevent two requests from reading the same total and both passing the limit check.
        Claim? claim = await _unitOfWork.Claims.GetByIdForUpdateAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<RecordPaymentResult>.NotFound(ClaimErrors.NotFound(claimId));
        }

        // Checked before the row version: the original request changed it, so a retry carries a stale one.
        // The claim lock above makes requests with the same key run one at a time, so a concurrent retry
        // waits for the first request and then finds its key here.
        if (idempotencyKey is not null)
        {
            ClaimPaymentIdempotency? earlier =
                await _unitOfWork.ClaimPayments.GetIdempotencyAsync(claimId, idempotencyKey, cancellationToken);

            if (earlier is not null)
            {
                return Replay(earlier, request, idempotencyKey);
            }
        }

        if (!claim.RowVersion.AsSpan().SequenceEqual(request.RowVersion))
        {
            return ServiceResult<RecordPaymentResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        if (!ClaimFinancialRules.CanReceivePayments(claim.Status) || claim.ApprovedAmount is not > 0m)
        {
            return ServiceResult<RecordPaymentResult>.Conflict(ClaimErrors.PaymentNotAllowed(claim.Status));
        }

        decimal approvedAmount = claim.ApprovedAmount.Value;
        decimal settledBefore = await _unitOfWork.ClaimPayments.GetCompletedAmountByClaimIdAsync(claimId, cancellationToken);

        decimal amount = request.Amount!.Value;
        PaymentStatus paymentStatus = request.PaymentStatus!.Value;
        bool completed = paymentStatus == PaymentStatus.Completed;

        // No single payment may exceed the approved amount, whatever its status: a larger pending payment could never
        // be completed, and a larger failed one is not a payment that could have been made.
        if (amount > approvedAmount)
        {
            return ServiceResult<RecordPaymentResult>.Conflict(ClaimErrors.PaymentAboveApprovedAmount(amount, approvedAmount));
        }

        // Pending and failed payments do not count towards the settled amount, so only a completed payment
        // can breach the approved amount.
        if (completed && settledBefore + amount > approvedAmount)
        {
            return ServiceResult<RecordPaymentResult>.Conflict(
                ClaimErrors.PaymentLimitExceeded(amount, settledBefore, approvedAmount));
        }

        var payment = new ClaimPayment
        {
            ClaimId = claimId,
            Amount = amount,
            PaymentStatus = paymentStatus,
            PaymentDate = completed ? DateTime.UtcNow : null,
            PaymentReference = ClaimHistoryEntries.NormaliseText(request.PaymentReference)
        };

        await _unitOfWork.ClaimPayments.CreateAsync(payment, cancellationToken);

        decimal settledAfter = settledBefore + (completed ? amount : 0m);
        ClaimStatus previousStatus = claim.Status;
        claim.Status = ClaimSettlement.GetSettlementStatus(previousStatus, approvedAmount, settledAfter);
        ClaimStatusInvariant.Ensure(claim, previousStatus, settledAfter);

        // The claim is updated even when its status does not change: the payments are part of the claim, so
        // the new row version tells other clients that their copy (settled and remaining amounts) is stale.
        if (!await _unitOfWork.Claims.UpdateAsync(claim, cancellationToken))
        {
            return ServiceResult<RecordPaymentResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        if (claim.Status != previousStatus)
        {
            await _unitOfWork.ClaimHistory.CreateAsync(
                ClaimHistoryEntries.StatusChange(
                    claimId, previousStatus, claim.Status, SettlementReason(payment, settledAfter, approvedAmount), actingUserId),
                cancellationToken);
        }

        var result = new RecordPaymentResult
        {
            ClaimId = claimId,
            Payment = ClaimMappings.ToPaymentItem(payment),
            PreviousStatus = previousStatus,
            Status = claim.Status,
            ApprovedAmount = approvedAmount,
            SettledAmount = settledAfter,
            RemainingAmount = approvedAmount - settledAfter,
            UpdatedOn = claim.UpdatedOn,
            RowVersion = claim.RowVersion
        };

        if (idempotencyKey is not null)
        {
            // Same transaction as the payment: both are stored or neither is. The primary key
            // (ClaimId, IdempotencyKey) is the database's guarantee of one payment per key.
            await _unitOfWork.ClaimPayments.CreateIdempotencyAsync(
                new ClaimPaymentIdempotency
                {
                    ClaimId = claimId,
                    IdempotencyKey = idempotencyKey,
                    PaymentId = payment.PaymentId,
                    ResponseJson = JsonSerializer.Serialize(result, SnapshotJsonOptions)
                },
                cancellationToken);
        }

        return ServiceResult<RecordPaymentResult>.Success(result);
    }

    /// <summary>
    /// Returns the stored response when the request is the same payment as the original (amount, payment status
    /// and reference); otherwise the key is being reused for a different payment, which is a conflict.
    /// </summary>
    private static ServiceResult<RecordPaymentResult> Replay(
        ClaimPaymentIdempotency earlier,
        RecordPaymentRequest request,
        string idempotencyKey)
    {
        RecordPaymentResult original = JsonSerializer.Deserialize<RecordPaymentResult>(earlier.ResponseJson, SnapshotJsonOptions)
            ?? throw new InvalidOperationException($"Idempotency record for payment '{earlier.PaymentId}' has no response.");

        bool samePayment =
            original.Payment.Amount == request.Amount &&
            original.Payment.PaymentStatus == request.PaymentStatus &&
            string.Equals(original.Payment.PaymentReference, ClaimHistoryEntries.NormaliseText(request.PaymentReference), StringComparison.Ordinal);

        if (!samePayment)
        {
            return ServiceResult<RecordPaymentResult>.Conflict(ClaimErrors.IdempotencyKeyReused(idempotencyKey));
        }

        original.Replayed = true;
        return ServiceResult<RecordPaymentResult>.Success(original);
    }

    /// <summary>
    /// Under the claim-row lock (shared with recording payments): find the payment, check the row version and the
    /// payment's lifecycle, check the limit for a completion, update the payment (compare-and-set on Pending),
    /// recalculate the settlement, update the claim and record history.
    /// </summary>
    private async Task<ServiceResult<PaymentStatusUpdateResult>> UpdateStatusInTransactionAsync(
        Guid claimId,
        Guid paymentId,
        UpdatePaymentStatusRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken)
    {
        Claim? claim = await _unitOfWork.Claims.GetByIdForUpdateAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<PaymentStatusUpdateResult>.NotFound(ClaimErrors.NotFound(claimId));
        }

        ClaimPayment? payment = await _unitOfWork.ClaimPayments.GetByIdAsync(paymentId, cancellationToken);

        if (payment is null || payment.ClaimId != claimId)
        {
            return ServiceResult<PaymentStatusUpdateResult>.NotFound(ClaimErrors.PaymentNotFound(claimId, paymentId));
        }

        if (!claim.RowVersion.AsSpan().SequenceEqual(request.RowVersion))
        {
            return ServiceResult<PaymentStatusUpdateResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        PaymentStatus previousPaymentStatus = payment.PaymentStatus;
        PaymentStatus newPaymentStatus = request.PaymentStatus!.Value;

        if (!PaymentStatusTransitions.IsAllowed(previousPaymentStatus, newPaymentStatus))
        {
            return ServiceResult<PaymentStatusUpdateResult>.Conflict(
                ClaimErrors.InvalidPaymentStatusTransition(previousPaymentStatus, newPaymentStatus));
        }

        bool completing = newPaymentStatus == PaymentStatus.Completed;
        decimal settledBefore = await _unitOfWork.ClaimPayments.GetCompletedAmountByClaimIdAsync(claimId, cancellationToken);

        if (completing)
        {
            if (!ClaimFinancialRules.CanReceivePayments(claim.Status) || claim.ApprovedAmount is not > 0m)
            {
                return ServiceResult<PaymentStatusUpdateResult>.Conflict(ClaimErrors.PaymentNotAllowed(claim.Status));
            }

            // Pending amounts were not limited when recorded, so the limit is checked when one is completed.
            if (settledBefore + payment.Amount > claim.ApprovedAmount.Value)
            {
                return ServiceResult<PaymentStatusUpdateResult>.Conflict(
                    ClaimErrors.PaymentLimitExceeded(payment.Amount, settledBefore, claim.ApprovedAmount.Value));
            }
        }

        payment.PaymentStatus = newPaymentStatus;
        payment.PaymentDate = completing ? DateTime.UtcNow : null;
        payment.PaymentReference = ClaimHistoryEntries.NormaliseText(request.PaymentReference) ?? payment.PaymentReference;

        // The claim lock already serialises changes; the Pending condition guarantees a terminal status is never
        // overwritten even if a writer bypassed the lock.
        if (!await _unitOfWork.ClaimPayments.UpdateStatusAsync(payment, previousPaymentStatus, cancellationToken))
        {
            return ServiceResult<PaymentStatusUpdateResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        decimal settledAfter = settledBefore + (completing ? payment.Amount : 0m);
        decimal approvedAmount = claim.ApprovedAmount ?? 0m;
        ClaimStatus previousStatus = claim.Status;

        if (completing)
        {
            claim.Status = ClaimSettlement.GetSettlementStatus(previousStatus, approvedAmount, settledAfter);
            ClaimStatusInvariant.Ensure(claim, previousStatus, settledAfter);
        }

        // Updated even without a status change, so the claim's row version tells other clients their copy is stale.
        if (!await _unitOfWork.Claims.UpdateAsync(claim, cancellationToken))
        {
            return ServiceResult<PaymentStatusUpdateResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        await _unitOfWork.ClaimHistory.CreateAsync(
            ClaimHistoryEntries.PaymentStatusChange(payment, previousPaymentStatus, request.Reason, actingUserId),
            cancellationToken);

        if (claim.Status != previousStatus)
        {
            await _unitOfWork.ClaimHistory.CreateAsync(
                ClaimHistoryEntries.StatusChange(
                    claimId, previousStatus, claim.Status, SettlementReason(payment, settledAfter, approvedAmount), actingUserId),
                cancellationToken);
        }

        return ServiceResult<PaymentStatusUpdateResult>.Success(new PaymentStatusUpdateResult
        {
            ClaimId = claimId,
            Payment = ClaimMappings.ToPaymentItem(payment),
            PreviousPaymentStatus = previousPaymentStatus,
            PreviousStatus = previousStatus,
            Status = claim.Status,
            ApprovedAmount = approvedAmount,
            SettledAmount = settledAfter,
            RemainingAmount = approvedAmount - settledAfter,
            UpdatedOn = claim.UpdatedOn,
            RowVersion = claim.RowVersion
        });
    }

    private static string SettlementReason(ClaimPayment payment, decimal settledAmount, decimal approvedAmount)
    {
        string reference = payment.PaymentReference is null ? string.Empty : $" {payment.PaymentReference}";

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Completed payment{reference} of {payment.Amount:0.00}; settled {settledAmount:0.00} of {approvedAmount:0.00}.");
    }
}
