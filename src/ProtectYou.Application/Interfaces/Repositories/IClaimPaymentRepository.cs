using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Interfaces.Repositories;

/// <summary>
/// Persistence for claim payments. The rule that completed payments must not exceed the approved
/// amount spans several rows, so the application checks it inside the same transaction as the write.
/// </summary>
public interface IClaimPaymentRepository
{
    /// <returns>The payment, or <c>null</c> if it does not exist.</returns>
    Task<ClaimPayment?> GetByIdAsync(Guid paymentId, CancellationToken cancellationToken = default);

    /// <returns>The claim's payments, oldest first.</returns>
    Task<IReadOnlyList<ClaimPayment>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <returns>The sum of the claim's completed payments, or 0 if there are none.</returns>
    Task<decimal> GetCompletedAmountByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts the payment. A new <see cref="ClaimPayment.PaymentId"/> is generated when it is empty.
    /// <see cref="ClaimPayment.CreatedOn"/> (UTC) is set from the database.
    /// </summary>
    Task CreateAsync(ClaimPayment payment, CancellationToken cancellationToken = default);

    /// <returns>The record of the payment created with this idempotency key for the claim, or <c>null</c>.</returns>
    Task<ClaimPaymentIdempotency?> GetIdempotencyAsync(
        Guid claimId,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the idempotency key with the payment it created and the response. The primary key
    /// (ClaimId, IdempotencyKey) rejects a second record for the same key and claim.
    /// <see cref="ClaimPaymentIdempotency.CreatedOn"/> (UTC) is set from the database.
    /// </summary>
    Task CreateIdempotencyAsync(ClaimPaymentIdempotency record, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the payment's status, payment date and payment reference, only if the payment belongs to
    /// <see cref="ClaimPayment.ClaimId"/> and its stored status is still <paramref name="expectedStatus"/>
    /// (compare-and-set, so a status already changed by someone else is never overwritten).
    /// </summary>
    /// <returns><c>false</c> if no such payment is in the expected status.</returns>
    Task<bool> UpdateStatusAsync(
        ClaimPayment payment,
        Core.Enums.PaymentStatus expectedStatus,
        CancellationToken cancellationToken = default);
}
