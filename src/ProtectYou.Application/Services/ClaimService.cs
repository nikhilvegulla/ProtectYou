using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Application.Validators;

namespace ProtectYou.Application.Services;

public sealed class ClaimService : IClaimService
{
    private readonly IClaimRepository _claimRepository;
    private readonly ClaimListQueryValidator _claimListQueryValidator;

    public ClaimService(IClaimRepository claimRepository, ClaimListQueryValidator claimListQueryValidator)
    {
        _claimRepository = claimRepository;
        _claimListQueryValidator = claimListQueryValidator;
    }

    public async Task<ServiceResult<PagedResult<ClaimListItem>>> GetClaimsAsync(
        ClaimListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        IReadOnlyDictionary<string, string[]> errors = _claimListQueryValidator.Validate(query);

        if (errors.Count > 0)
        {
            return ServiceResult<PagedResult<ClaimListItem>>.Invalid(errors);
        }

        var criteria = ToCriteria(query);

        PagedResult<ClaimListItem> page = await _claimRepository.SearchAsync(criteria, cancellationToken);
        return ServiceResult<PagedResult<ClaimListItem>>.Success(page);
    }

    private static ClaimListCriteria ToCriteria(ClaimListQuery query)
    {
        string? claimNumberSearch = query.ClaimNumber?.Trim();

        return new ClaimListCriteria
        {
            AdjusterId = query.AdjusterId,
            Status = query.ClaimStatus,
            IncidentDateFrom = query.IncidentDateFrom,
            IncidentDateTo = query.IncidentDateTo,
            ClaimNumberSearch = string.IsNullOrEmpty(claimNumberSearch) ? null : claimNumberSearch,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize
        };
    }
}
