using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>One row of the claim list.</summary>
public sealed class ClaimListItem
{
    public Guid ClaimId { get; set; }

    public string ClaimNumber { get; set; } = string.Empty;

    public ClaimStatus Status { get; set; }

    public decimal ClaimedAmount { get; set; }

    public Guid PolicyId { get; set; }

    public DateOnly IncidentDate { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedOn { get; set; }

    public Guid AdjusterId { get; set; }

    public Guid ClaimedBy { get; set; }

    public decimal EstimatedLiability { get; set; }

    public decimal? ApprovedAmount { get; set; }

    /// <summary>Name of the assigned adjuster.</summary>
    public string AdjusterName { get; set; } = string.Empty;

    /// <summary>Name of the claimant (<see cref="ClaimedBy"/>).</summary>
    public string ClaimantName { get; set; } = string.Empty;

    public string PolicyNumber { get; set; } = string.Empty;

    /// <summary>ISO 4217 currency of the policy; every amount on the claim is in this currency.</summary>
    public string CurrencyCode { get; set; } = string.Empty;
}
