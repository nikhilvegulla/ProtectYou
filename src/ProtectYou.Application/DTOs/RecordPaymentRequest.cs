using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Body of <c>POST /api/v1/claims/{claimId}/payments</c>.</summary>
public sealed class RecordPaymentRequest
{
    public const int PaymentReferenceMaxLength = 100;

    /// <summary>Required. Greater than zero, at most two decimal places.</summary>
    public decimal? Amount { get; set; }

    /// <summary>Optional, for example the bank or payment-provider reference. Surrounding whitespace is ignored.</summary>
    public string? PaymentReference { get; set; }

    /// <summary>Required. A <see cref="Core.Enums.PaymentStatus"/> value (number in JSON). Only Completed counts as settled.</summary>
    public PaymentStatus? PaymentStatus { get; set; }

    /// <summary>Required. The claim's row version as last read by the client (base64 in JSON).</summary>
    public byte[]? RowVersion { get; set; }
}
