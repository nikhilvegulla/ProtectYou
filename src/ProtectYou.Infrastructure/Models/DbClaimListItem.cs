namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of the claim-list projection. Status is the SMALLINT value, not the enum name.</summary>
internal sealed class DbClaimListItem
{
    public Guid ClaimId { get; set; }

    public string ClaimNumber { get; set; } = string.Empty;

    public short Status { get; set; }

    public decimal ClaimedAmount { get; set; }

    public Guid PolicyId { get; set; }

    public DateOnly IncidentDate { get; set; }

    public DateTime CreatedOn { get; set; }

    public Guid AdjusterId { get; set; }

    public Guid ClaimedBy { get; set; }

    public decimal EstimatedLiability { get; set; }

    public decimal? ApprovedAmount { get; set; }

    public string AdjusterName { get; set; } = string.Empty;

    public string ClaimantName { get; set; } = string.Empty;

    public string PolicyNumber { get; set; } = string.Empty;

    public string CurrencyCode { get; set; } = string.Empty;
}
