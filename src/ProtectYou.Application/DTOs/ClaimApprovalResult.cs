using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Response of a successful approval.</summary>
public sealed class ClaimApprovalResult
{
    public Guid ClaimId { get; init; }

    public ClaimStatus PreviousStatus { get; init; }

    /// <summary>Approved when the approved amount equals the estimated liability, otherwise PartiallyApproved.</summary>
    public ClaimStatus Status { get; init; }

    public decimal ApprovedAmount { get; init; }

    public decimal EstimatedLiability { get; init; }

    public decimal ClaimedAmount { get; init; }

    /// <summary>UTC.</summary>
    public DateTime? UpdatedOn { get; init; }

    /// <summary>The claim's new concurrency token (base64 in JSON), for the client's next change.</summary>
    public byte[] RowVersion { get; init; } = [];
}
