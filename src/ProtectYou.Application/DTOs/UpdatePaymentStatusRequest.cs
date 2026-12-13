using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Body of <c>POST /api/v1/claims/{claimId}/payments/{paymentId}/status</c>.</summary>
public sealed class UpdatePaymentStatusRequest
{
    /// <summary>
    /// Shorter than the 500-character history column: the entry's reason also names the payment (up to about
    /// 170 characters with a 100-character reference).
    /// </summary>
    public const int ReasonMaxLength = 300;

    /// <summary>Required. Completed (2) or Failed (3); a payment can only leave Pending.</summary>
    public PaymentStatus? PaymentStatus { get; set; }

    /// <summary>Optional. Replaces the stored reference when supplied (for example the bank's reference on completion).</summary>
    public string? PaymentReference { get; set; }

    /// <summary>Optional explanation, saved on the history entry.</summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Required. The claim's row version as last read by the client (base64 in JSON): payments are part of
    /// the claim, so a change to the claim or any of its payments makes it stale.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
