using System.Globalization;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Services;

/// <summary>The not-found and conflict errors returned by the claim services.</summary>
internal static class ClaimErrors
{
    public static ServiceError NotFound(Guid claimId) => new(
        ServiceErrorCodes.ClaimNotFound,
        "Claim not found.",
        $"Claim '{claimId}' does not exist.");

    public static ServiceError ConcurrencyConflict(Guid claimId) => new(
        ServiceErrorCodes.ConcurrencyConflict,
        "The claim was changed by someone else.",
        $"Claim '{claimId}' has been modified since it was read. Reload the claim and try again.");

    public static ServiceError InvalidTransition(ClaimStatus current, ClaimStatus requested)
    {
        string detail = ClaimStatusTransitions.IsTerminal(current)
            ? $"{current} is a terminal status; the claim cannot move to {requested}."
            : $"A claim cannot move from {current} to {requested}. Allowed next statuses: " +
              $"{string.Join(", ", ClaimStatusTransitions.GetAllowedNextStatuses(current))}.";

        return new ServiceError(ServiceErrorCodes.InvalidStatusTransition, "Status transition not allowed.", detail);
    }

    public static ServiceError AssessmentNotAllowed(ClaimStatus status) => new(
        ServiceErrorCodes.AssessmentNotAllowed,
        "The claim cannot be assessed in its current status.",
        $"A claim can be assessed only while it is {string.Join(" or ", ClaimFinancialRules.AssessableStatuses)}; " +
        $"this claim is {status}.");

    public static ServiceError LiabilityBelowApprovedAmount(decimal estimatedLiability, decimal approvedAmount) => new(
        ServiceErrorCodes.AssessmentNotAllowed,
        "The estimated liability cannot be lower than the approved amount.",
        $"The estimated liability ({Format(estimatedLiability)}) is lower than the amount already approved " +
        $"({Format(approvedAmount)}).");

    public static ServiceError ApprovalNotAllowed(ClaimStatus status)
    {
        string detail = ClaimStatusTransitions.IsTerminal(status)
            ? $"{status} is a terminal status; the claim cannot be approved."
            : $"A claim can be approved only while it is {ClaimStatus.UnderReview}; this claim is {status}.";

        return new ServiceError(ServiceErrorCodes.InvalidStatusTransition, "The claim cannot be approved in its current status.", detail);
    }

    public static ServiceError FinancialAssessmentRequired() => new(
        ServiceErrorCodes.FinancialAssessmentRequired,
        "The claim has not been assessed.",
        "Record an estimated liability above zero (PUT financial-assessment) before approving the claim.");

    public static ServiceError ApprovalExceedsLimit(decimal approvedAmount, string limitName, decimal limit) => new(
        ServiceErrorCodes.ApprovalAmountExceedsLimit,
        "The approved amount is too high.",
        $"The approved amount ({Format(approvedAmount)}) exceeds the {limitName} ({Format(limit)}).");

    public static ServiceError PaymentNotAllowed(ClaimStatus status)
    {
        string detail = status switch
        {
            ClaimStatus.Rejected => "Payments cannot be recorded against a rejected claim.",
            ClaimStatus.Settled => "The claim is already settled; the approved amount has been paid in full.",
            _ when ClaimFinancialRules.CanReceivePayments(status) =>
                "The claim has no approved amount above zero to pay against.",
            _ => $"Payments can be recorded only once the claim is approved; this claim is {status}."
        };

        return new ServiceError(ServiceErrorCodes.PaymentNotAllowed, "The claim cannot receive payments.", detail);
    }

    public static ServiceError PaymentLimitExceeded(decimal amount, decimal settledAmount, decimal approvedAmount) => new(
        ServiceErrorCodes.PaymentLimitExceeded,
        "The payment exceeds the approved amount.",
        $"Completed payments would total {Format(settledAmount + amount)}, above the approved amount " +
        $"({Format(approvedAmount)}). At most {Format(approvedAmount - settledAmount)} remains to be paid.");

    public static ServiceError PaymentAboveApprovedAmount(decimal amount, decimal approvedAmount) => new(
        ServiceErrorCodes.PaymentLimitExceeded,
        "The payment exceeds the approved amount.",
        $"A payment of {Format(amount)} is above the approved amount ({Format(approvedAmount)}). No payment, " +
        "whatever its status, may exceed the approved amount.");

    public static ServiceError IdempotencyKeyReused(string idempotencyKey) => new(
        ServiceErrorCodes.IdempotencyKeyReused,
        "The idempotency key was already used for a different payment.",
        $"Idempotency key '{idempotencyKey}' already recorded a payment for this claim with a different amount, " +
        "payment status or payment reference. Use a new key for a new payment.");

    public static ServiceError PaymentNotFound(Guid claimId, Guid paymentId) => new(
        ServiceErrorCodes.PaymentNotFound,
        "Payment not found.",
        $"Claim '{claimId}' has no payment '{paymentId}'.");

    public static ServiceError DocumentNotFound(Guid claimId, Guid documentId) => new(
        ServiceErrorCodes.DocumentNotFound,
        "Document not found.",
        $"Claim '{claimId}' has no document '{documentId}'.");

    public static ServiceError DocumentFileMissing(Guid documentId) => new(
        ServiceErrorCodes.DocumentFileMissing,
        "The document's file is not available.",
        $"Document '{documentId}' is recorded, but its file could not be found in document storage.");

    public static ServiceError InvalidPaymentStatusTransition(PaymentStatus current, PaymentStatus requested) => new(
        ServiceErrorCodes.InvalidPaymentStatusTransition,
        "The payment status cannot be changed.",
        $"The payment is {current}, which is final; it cannot be changed to {requested}. Only a Pending payment can be completed or failed.");

    private static string Format(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
