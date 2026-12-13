using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Interfaces.Repositories;

/// <summary>
/// Persistence for claims only. Status transitions and financial rules are enforced by the
/// application before calling <see cref="UpdateAsync"/>.
/// </summary>
public interface IClaimRepository
{
    /// <returns>The claim, or <c>null</c> if it does not exist.</returns>
    Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the claim and holds an update lock on its row until the current transaction ends, so other
    /// transactions that lock or change the same claim wait for this one. Used to serialise payments against
    /// a claim's approved amount.
    /// </summary>
    /// <returns>The claim, or <c>null</c> if it does not exist (no lock is then held).</returns>
    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    Task<Claim?> GetByIdForUpdateAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <returns>The claim, or <c>null</c> if no claim has this number.</returns>
    Task<Claim?> GetByClaimNumberAsync(string claimNumber, CancellationToken cancellationToken = default);

    /// <returns>The adjuster's claims, newest first.</returns>
    Task<IReadOnlyList<Claim>> GetClaimsByAdjusterAsync(Guid adjusterId, CancellationToken cancellationToken = default);

    /// <returns>Claims in the given status, newest first.</returns>
    Task<IReadOnlyList<Claim>> GetClaimsByStatusAsync(ClaimStatus status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns one page of claims matching every supplied filter, ordered by CreatedOn then
    /// ClaimNumber, both descending. A page past the last one is empty but still reports the totals.
    /// </summary>
    Task<PagedResult<ClaimListItem>> SearchAsync(ClaimListCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the claims matching the filters of <paramref name="criteria"/>, grouped by status, in one query.
    /// <see cref="ClaimListCriteria.Status"/> and paging are ignored.
    /// </summary>
    /// <returns>Counts keyed by status; statuses with no matching claims are absent.</returns>
    Task<IReadOnlyDictionary<ClaimStatus, int>> CountByStatusAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sums the outstanding exposure of the open claims (every status except Settled and Rejected) matching the
    /// filters of <paramref name="criteria"/>, grouped by policy currency, in one query.
    /// <see cref="ClaimListCriteria.Status"/> and paging are ignored.
    /// </summary>
    /// <returns>One entry per currency with open claims, ordered by currency code; empty when none match.</returns>
    Task<IReadOnlyList<CurrencyExposure>> GetExposureByCurrencyAsync(
        ClaimListCriteria criteria,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts the claim. A new <see cref="Claim.ClaimId"/> is generated when it is empty.
    /// <see cref="Claim.CreatedOn"/> (UTC) and <see cref="Claim.RowVersion"/> are set from the database.
    /// </summary>
    Task CreateAsync(Claim claim, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the mutable fields (status, adjuster, estimated liability, approved amount, repairer estimate
    /// and description) if <see cref="Claim.RowVersion"/> still matches the stored row. On success,
    /// <see cref="Claim.UpdatedOn"/> (UTC) and <see cref="Claim.RowVersion"/> are refreshed from the database.
    /// </summary>
    /// <returns>
    /// <c>false</c> if the claim does not exist or was changed by someone else since it was read.
    /// </returns>
    Task<bool> UpdateAsync(Claim claim, CancellationToken cancellationToken = default);
}
