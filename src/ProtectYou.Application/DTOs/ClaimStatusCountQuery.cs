namespace ProtectYou.Application.DTOs;

/// <summary>
/// Query-string parameters for <c>GET /api/v1/claims/status-counts</c>: the same filters as
/// <see cref="ClaimListQuery"/> without status and paging, because the counts are broken down by status.
/// Validated by <see cref="Validators.ClaimListQueryValidator"/>.
/// </summary>
public sealed class ClaimStatusCountQuery
{
    /// <inheritdoc cref="ClaimListQuery.AdjusterId"/>
    public Guid? AdjusterId { get; set; }

    /// <inheritdoc cref="ClaimListQuery.IncidentDateFrom"/>
    public DateOnly? IncidentDateFrom { get; set; }

    /// <inheritdoc cref="ClaimListQuery.IncidentDateTo"/>
    public DateOnly? IncidentDateTo { get; set; }

    /// <inheritdoc cref="ClaimListQuery.ClaimNumber"/>
    public string? ClaimNumber { get; set; }
}
