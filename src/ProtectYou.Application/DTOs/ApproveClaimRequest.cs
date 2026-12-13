namespace ProtectYou.Application.DTOs;

/// <summary>
/// Body of <c>POST /api/v1/claims/{claimId}/approval</c>. The resulting status (Approved or
/// PartiallyApproved) is derived from the amount; the client does not choose it.
/// </summary>
public sealed class ApproveClaimRequest
{
    public const int ReasonMaxLength = UpdateClaimStatusRequest.ReasonMaxLength;

    /// <summary>Required. Greater than zero, at most two decimal places.</summary>
    public decimal? ApprovedAmount { get; set; }

    /// <summary>Optional explanation, stored with the history entries. Surrounding whitespace is ignored.</summary>
    public string? Reason { get; set; }

    /// <summary>Required. The claim's row version as last read by the client (base64 in JSON).</summary>
    public byte[]? RowVersion { get; set; }
}
