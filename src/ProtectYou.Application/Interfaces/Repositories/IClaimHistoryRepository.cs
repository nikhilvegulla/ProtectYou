using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Interfaces.Repositories;

/// <summary>Append-only audit history for claims.</summary>
public interface IClaimHistoryRepository
{
    /// <returns>The claim's history, oldest first.</returns>
    Task<IReadOnlyList<ClaimHistory>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts the entry. A new <see cref="ClaimHistory.ClaimHistoryId"/> is generated when it is empty.
    /// <see cref="ClaimHistory.ActionTakenOn"/> (UTC) is set from the database.
    /// </summary>
    Task CreateAsync(ClaimHistory history, CancellationToken cancellationToken = default);
}
