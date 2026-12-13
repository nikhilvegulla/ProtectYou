using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

public sealed class ClaimPaymentItem
{
    public Guid PaymentId { get; init; }

    public decimal Amount { get; init; }

    public PaymentStatus PaymentStatus { get; init; }

    public DateTime? PaymentDate { get; init; }

    public string? PaymentReference { get; init; }

    /// <summary>When the payment was recorded (UTC).</summary>
    public DateTime CreatedOn { get; init; }
}
