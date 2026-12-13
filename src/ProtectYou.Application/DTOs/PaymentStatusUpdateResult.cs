using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Response of a payment status change: the payment and the claim's settlement position after it.</summary>
public sealed class PaymentStatusUpdateResult
{
    public Guid ClaimId { get; init; }

    public ClaimPaymentItem Payment { get; init; } = new();

    public PaymentStatus PreviousPaymentStatus { get; init; }

    /// <summary>The claim's status before the change.</summary>
    public ClaimStatus PreviousStatus { get; init; }

    /// <summary>The claim's status after the change: PartiallySettled or Settled once a completion settles it.</summary>
    public ClaimStatus Status { get; init; }

    public decimal ApprovedAmount { get; init; }

    /// <summary>Sum of completed payments, including this one if it was completed.</summary>
    public decimal SettledAmount { get; init; }

    /// <summary><c>ApprovedAmount - SettledAmount</c>.</summary>
    public decimal RemainingAmount { get; init; }

    /// <summary>UTC.</summary>
    public DateTime? UpdatedOn { get; init; }

    /// <summary>The claim's new concurrency token (base64 in JSON).</summary>
    public byte[] RowVersion { get; init; } = [];
}
