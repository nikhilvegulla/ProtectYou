using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests.Fakes;

/// <summary>
/// Records <see cref="SearchAsync"/>, <see cref="CountByStatusAsync"/> and <see cref="GetExposureByCurrencyAsync"/> calls; every other member is unused
/// by the claim service.
/// </summary>
internal sealed class FakeClaimRepository : IClaimRepository
{
    public List<(ClaimListCriteria Criteria, CancellationToken CancellationToken)> SearchCalls { get; } = [];

    public PagedResult<ClaimListItem> SearchResult { get; set; } = new([], 1, 10, 0);

    public Task<PagedResult<ClaimListItem>> SearchAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        SearchCalls.Add((criteria, cancellationToken));
        return Task.FromResult(SearchResult);
    }

    public List<(ClaimListCriteria Criteria, CancellationToken CancellationToken)> CountCalls { get; } = [];

    public IReadOnlyDictionary<ClaimStatus, int> CountResult { get; set; } = new Dictionary<ClaimStatus, int>();

    public Task<IReadOnlyDictionary<ClaimStatus, int>> CountByStatusAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        CountCalls.Add((criteria, cancellationToken));
        return Task.FromResult(CountResult);
    }

    public List<(ClaimListCriteria Criteria, CancellationToken CancellationToken)> ExposureCalls { get; } = [];

    public IReadOnlyList<CurrencyExposure> ExposureResult { get; set; } = [];

    public Task<IReadOnlyList<CurrencyExposure>> GetExposureByCurrencyAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        ExposureCalls.Add((criteria, cancellationToken));
        return Task.FromResult(ExposureResult);
    }

    public Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<Claim?> GetByIdForUpdateAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<Claim?> GetByClaimNumberAsync(string claimNumber, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Claim>> GetClaimsByAdjusterAsync(Guid adjusterId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Claim>> GetClaimsByStatusAsync(ClaimStatus status, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task CreateAsync(Claim claim, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<bool> UpdateAsync(Claim claim, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
