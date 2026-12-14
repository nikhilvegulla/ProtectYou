using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Interfaces.Services;

public interface IClaimDetailsService
{
    /// <summary>
    /// Returns the claim with its claimant, adjuster, policy, payment summary, documents and history
    /// (newest first).
    /// </summary>
    /// <returns>The details; validation errors for an empty ID; not found when the claim does not exist.</returns>
    Task<ServiceResult<ClaimDetails>> GetClaimDetailsAsync(Guid claimId, CancellationToken cancellationToken = default);

    /// <summary>Returns the claim's audit history, newest first.</summary>
    /// <returns>The history (possibly empty); validation errors for an empty ID; not found when the claim does not exist.</returns>
    Task<ServiceResult<IReadOnlyList<ClaimHistoryItem>>> GetHistoryAsync(Guid claimId, CancellationToken cancellationToken = default);
}
