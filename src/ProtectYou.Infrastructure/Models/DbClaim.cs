namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.Claim. Status is the SMALLINT value, not the enum name.</summary>
internal sealed class DbClaim
{
    public Guid ClaimId { get; set; }

    public string ClaimNumber { get; set; } = string.Empty;

    public Guid ClaimedBy { get; set; }

    public short Status { get; set; }

    public decimal ClaimedAmount { get; set; }

    public Guid PolicyId { get; set; }

    public DateOnly IncidentDate { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedOn { get; set; }

    public Guid AdjusterId { get; set; }

    public decimal EstimatedLiability { get; set; }

    public DateTime? UpdatedOn { get; set; }

    public decimal? ApprovedAmount { get; set; }

    public decimal? RepairerEstimateAmount { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
