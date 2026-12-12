using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Services;

public interface IClaimService
{
    /// <summary>
    /// Returns one page of claims matching the query, newest first (CreatedOn, then ClaimNumber, descending).
    /// </summary>
    /// <returns>The page, or validation errors when the query is invalid.</returns>
    Task<ServiceResult<PagedResult<ClaimListItem>>> GetClaimsAsync(
        ClaimListQuery query,
        CancellationToken cancellationToken = default);
}
