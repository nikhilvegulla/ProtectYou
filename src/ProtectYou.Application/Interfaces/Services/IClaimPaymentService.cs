using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Interfaces.Services;

/// <summary>Payments against a claim's approved amount, and the settlement status they drive.</summary>
public interface IClaimPaymentService
{
    /// <summary>
    /// Records a payment and, for a completed one, moves the claim to PartiallySettled or Settled. The claim
    /// row is locked for the whole transaction, so concurrent payments for the same claim are checked one at
    /// a time against the approved amount.
    /// </summary>
    /// <param name="idempotencyKey">
    /// Optional client key for safe retries. The first successful request stores it with the payment; a later
    /// request with the same key and the same amount, payment status and reference returns the stored response
    /// (<see cref="RecordPaymentResult.Replayed"/>) without recording another payment, and one with a different
    /// payload is a conflict. Failed requests are not stored, so they can be retried with the same key.
    /// </param>
    /// <returns>
    /// The payment and the claim's settlement position; validation errors; not found; or a conflict for a
    /// stale row version, a status that does not accept payments, a completed payment above what remains, or
    /// an idempotency key already used for a different payment.
    /// </returns>
    Task<ServiceResult<RecordPaymentResult>> RecordPaymentAsync(
        Guid claimId,
        RecordPaymentRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a Pending payment to Completed or Failed. Completing it adds it to the settled amount (within the
    /// approved amount) and may move the claim to PartiallySettled or Settled. The payment, the claim and the
    /// history entries are written in one transaction, under the same claim-row lock as recording a payment.
    /// </summary>
    /// <returns>
    /// The payment and the claim's settlement position; validation errors; not found (claim or payment); or a
    /// conflict for a stale row version, a payment that is no longer Pending, a claim that cannot be paid, or a
    /// completion above what remains.
    /// </returns>
    Task<ServiceResult<PaymentStatusUpdateResult>> UpdatePaymentStatusAsync(
        Guid claimId,
        Guid paymentId,
        UpdatePaymentStatusRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the claim's payments, newest first, with its approved, settled and remaining amounts.</summary>
    /// <returns>The payment history; validation errors for an empty ID; not found when the claim does not exist.</returns>
    Task<ServiceResult<ClaimPaymentHistory>> GetPaymentsAsync(Guid claimId, CancellationToken cancellationToken = default);
}
