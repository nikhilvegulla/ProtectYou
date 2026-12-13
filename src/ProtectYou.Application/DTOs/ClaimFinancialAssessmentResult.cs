using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Response of a financial assessment update: the claim's amounts after the change.</summary>
public sealed class ClaimFinancialAssessmentResult
{
    public Guid ClaimId { get; init; }

    public ClaimStatus Status { get; init; }

    public decimal ClaimedAmount { get; init; }

    public decimal EstimatedLiability { get; init; }

    public decimal? RepairerEstimateAmount { get; init; }

    public decimal? ApprovedAmount { get; init; }

    /// <summary>UTC.</summary>
    public DateTime? UpdatedOn { get; init; }

    /// <summary>The claim's new concurrency token (base64 in JSON), for the client's next change.</summary>
    public byte[] RowVersion { get; init; } = [];
}
