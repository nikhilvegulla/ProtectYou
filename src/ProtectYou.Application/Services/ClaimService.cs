using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Enums;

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

    public async Task<ServiceResult<ClaimStatusCounts>> GetStatusCountsAsync(
        ClaimStatusCountQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        IReadOnlyDictionary<string, string[]> errors = _claimListQueryValidator.Validate(query);

        if (errors.Count > 0)
        {
            return ServiceResult<ClaimStatusCounts>.Invalid(errors);
        }

        ClaimListCriteria criteria = ToSummaryCriteria(query);

        IReadOnlyDictionary<ClaimStatus, int> counts =
            await _claimRepository.CountByStatusAsync(criteria, cancellationToken);

        // Every defined status is returned, so the client never has to guess what a missing entry means.
        // A status stored in the database but not defined in the enum is still part of the total.
        ClaimStatusCount[] perStatus = Enum.GetValues<ClaimStatus>()
            .Select(status => new ClaimStatusCount
            {
                Status = status,
                Count = counts.TryGetValue(status, out int count) ? count : 0
            })
            .ToArray();

        return ServiceResult<ClaimStatusCounts>.Success(new ClaimStatusCounts
        {
            TotalCount = counts.Values.Sum(),
            Counts = perStatus
        });
    }

    public async Task<ServiceResult<ClaimExposureSummary>> GetExposureSummaryAsync(
        ClaimStatusCountQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        IReadOnlyDictionary<string, string[]> errors = _claimListQueryValidator.Validate(query);

        if (errors.Count > 0)
        {
            return ServiceResult<ClaimExposureSummary>.Invalid(errors);
        }

        IReadOnlyList<CurrencyExposure> currencies =
            await _claimRepository.GetExposureByCurrencyAsync(ToSummaryCriteria(query), cancellationToken);

        return ServiceResult<ClaimExposureSummary>.Success(new ClaimExposureSummary { Currencies = currencies });
    }

    /// <summary>The list filters without status and paging, shared by the status counts and the exposure summary.</summary>
    private static ClaimListCriteria ToSummaryCriteria(ClaimStatusCountQuery query) => new()
    {
        AdjusterId = query.AdjusterId,
        IncidentDateFrom = query.IncidentDateFrom,
        IncidentDateTo = query.IncidentDateTo,
        ClaimNumberSearch = NormaliseClaimNumberSearch(query.ClaimNumber)
    };

    private static ClaimListCriteria ToCriteria(ClaimListQuery query) => new()
    {
        AdjusterId = query.AdjusterId,
        Status = query.ClaimStatus,
        IncidentDateFrom = query.IncidentDateFrom,
        IncidentDateTo = query.IncidentDateTo,
        ClaimNumberSearch = NormaliseClaimNumberSearch(query.ClaimNumber),
        PageNumber = query.PageNumber,
        PageSize = query.PageSize
    };

    private static string? NormaliseClaimNumberSearch(string? claimNumber)
    {
        string? trimmed = claimNumber?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
