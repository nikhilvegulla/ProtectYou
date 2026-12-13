using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Response of a recorded payment: the payment and the claim's settlement position after it.</summary>
public sealed class RecordPaymentResult
{
    public Guid ClaimId { get; init; }

    public ClaimPaymentItem Payment { get; init; } = new();

    public ClaimStatus PreviousStatus { get; init; }

    /// <summary>PartiallySettled or Settled once completed payments exist; otherwise unchanged.</summary>
    public ClaimStatus Status { get; init; }

    public decimal ApprovedAmount { get; init; }

    /// <summary>Sum of completed payments, including this one if it is completed.</summary>
    public decimal SettledAmount { get; init; }

    /// <summary><c>ApprovedAmount - SettledAmount</c>.</summary>
    public decimal RemainingAmount { get; init; }

    /// <summary>UTC.</summary>
    public DateTime? UpdatedOn { get; init; }

    /// <summary>
    /// The claim's new concurrency token (base64 in JSON). Every recorded payment changes it, because the
    /// payments are part of the claim.
    /// </summary>
    public byte[] RowVersion { get; init; } = [];

    /// <summary>
    /// <c>true</c> when this is the stored response of an earlier request with the same idempotency key:
    /// no payment was recorded by this request, and the amounts, status and row version are those of the
    /// original response (reload the claim for its current state).
    /// </summary>
    public bool Replayed { get; set; }
}
