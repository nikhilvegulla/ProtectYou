namespace ProtectYou.Application.DTOs;

/// <summary>
/// Body of <c>PUT /api/v1/claims/{claimId}/financial-assessment</c>: the adjuster's current assessment of
/// the claim. A PUT replaces the whole assessment, so an omitted or null
/// <see cref="RepairerEstimateAmount"/> clears the stored repairer estimate.
/// </summary>
public sealed class UpdateFinancialAssessmentRequest
{
    /// <summary>Required. Zero or more, at most two decimal places.</summary>
    public decimal? EstimatedLiability { get; set; }

    /// <summary>Optional. Zero or more, at most two decimal places; null clears it.</summary>
    public decimal? RepairerEstimateAmount { get; set; }

    /// <summary>Required. The claim's row version as last read by the client (base64 in JSON).</summary>
    public byte[]? RowVersion { get; set; }
}
