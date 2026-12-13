using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>
/// Body of <c>POST /api/v1/claims/{claimId}/status</c>: a request to move the claim to a new status.
/// Validated by <see cref="Validators.UpdateClaimStatusRequestValidator"/>; the transition itself is
/// checked against the claim lifecycle by the service.
/// </summary>
public sealed class UpdateClaimStatusRequest
{
    public const int ReasonMaxLength = 500;

    /// <summary>Required. A <see cref="ClaimStatus"/> value (number in JSON).</summary>
    public ClaimStatus? NewStatus { get; set; }

    /// <summary>Optional explanation, stored with the history entry. Surrounding whitespace is ignored.</summary>
    public string? Reason { get; set; }

    /// <summary>Required. The claim's <see cref="ClaimDetails.RowVersion"/> as last read by the client (base64 in JSON).</summary>
    public byte[]? RowVersion { get; set; }
}
