using ProtectYou.Core.Enums;

namespace ProtectYou.Core.Entities;

public sealed class Claim
{
    public Guid ClaimId { get; set; }

    public string ClaimNumber { get; set; } = string.Empty;

    /// <summary>The claimant (<see cref="User.UserId"/>).</summary>
    public Guid ClaimedBy { get; set; }

    public ClaimStatus Status { get; set; }

    /// <summary>The original amount requested by the claimant.</summary>
    public decimal ClaimedAmount { get; set; }

    public Guid PolicyId { get; set; }

    public DateOnly IncidentDate { get; set; }

    public string? Description { get; set; }

    /// <summary>UTC. Set by the database when the claim is created.</summary>
    public DateTime CreatedOn { get; set; }

    public Guid AdjusterId { get; set; }

    /// <summary>The adjuster's current assessment.</summary>
    public decimal EstimatedLiability { get; set; }

    /// <summary>UTC. Set by the database on every update.</summary>
    public DateTime? UpdatedOn { get; set; }

    public decimal? ApprovedAmount { get; set; }

    public decimal? RepairerEstimateAmount { get; set; }

    /// <summary>SQL Server ROWVERSION used for optimistic concurrency on updates.</summary>
    public byte[] RowVersion { get; set; } = [];
}
