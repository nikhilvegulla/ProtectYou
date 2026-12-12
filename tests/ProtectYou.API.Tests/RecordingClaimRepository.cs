using System.Collections.Concurrent;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.API.Tests;

/// <summary>Records <see cref="SearchAsync"/> calls and returns a configurable page.</summary>
public sealed class RecordingClaimRepository : IClaimRepository
{
    public ConcurrentQueue<(ClaimListCriteria Criteria, CancellationToken CancellationToken)> SearchCalls { get; } = new();

    public PagedResult<ClaimListItem> SearchResult { get; set; } = new([], 1, 10, 0);

    public Task<PagedResult<ClaimListItem>> SearchAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        SearchCalls.Enqueue((criteria, cancellationToken));
        return Task.FromResult(SearchResult);
    }

    public Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default) =>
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
