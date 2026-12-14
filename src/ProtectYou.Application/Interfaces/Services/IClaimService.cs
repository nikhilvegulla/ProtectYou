using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Interfaces.Services;

public interface IClaimService
{
    /// <summary>
    /// Returns one page of claims matching the query, newest first (CreatedOn, then ClaimNumber, descending).
    /// </summary>
    /// <returns>The page, or validation errors when the query is invalid.</returns>
    Task<ServiceResult<PagedResult<ClaimListItem>>> GetClaimsAsync(
        ClaimListQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the claims matching the query in each status, so a caseload overview needs one request
    /// instead of one per status.
    /// </summary>
    /// <returns>A count for every defined status (0 when none match), or validation errors.</returns>
    Task<ServiceResult<ClaimStatusCounts>> GetStatusCountsAsync(
        ClaimStatusCountQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Outstanding liability exposure of the open claims matching the query, one entry per policy currency.
    /// </summary>
    /// <returns>The exposure by currency (empty when no open claims match), or validation errors.</returns>
    Task<ServiceResult<ClaimExposureSummary>> GetExposureSummaryAsync(
        ClaimStatusCountQuery query,
        CancellationToken cancellationToken = default);
}
