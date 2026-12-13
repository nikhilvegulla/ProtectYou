using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Everything an adjuster needs to review one claim. Response of <c>GET /api/v1/claims/{claimId}</c>.</summary>
public sealed class ClaimDetails
{
    public Guid ClaimId { get; init; }

    public string ClaimNumber { get; init; } = string.Empty;

    public ClaimStatus Status { get; init; }

    public decimal ClaimedAmount { get; init; }

    public decimal EstimatedLiability { get; init; }

    public decimal? ApprovedAmount { get; init; }

    public decimal? RepairerEstimateAmount { get; init; }

    public DateOnly IncidentDate { get; init; }

    public string? Description { get; init; }

    /// <summary>UTC.</summary>
    public DateTime CreatedOn { get; init; }

    /// <summary>UTC; <c>null</c> until the claim is first updated.</summary>
    public DateTime? UpdatedOn { get; init; }

    /// <summary>
    /// Concurrency token (base64 in JSON). Send it back unchanged with a status change; the change is
    /// rejected if the claim has been modified since.
    /// </summary>
    public byte[] RowVersion { get; init; } = [];

    /// <summary><c>null</c> if the claimant record cannot be found.</summary>
    public ClaimUserSummary? Claimant { get; init; }

    /// <summary><c>null</c> if the adjuster record cannot be found.</summary>
    public ClaimUserSummary? Adjuster { get; init; }

    /// <summary><c>null</c> if the policy record cannot be found.</summary>
    public ClaimPolicySummary? Policy { get; init; }

    public ClaimPaymentSummary PaymentSummary { get; init; } = new();

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<ClaimDocumentItem> Documents { get; init; } = [];

    /// <summary>Newest first.</summary>
    public IReadOnlyList<ClaimHistoryItem> History { get; init; } = [];
}
