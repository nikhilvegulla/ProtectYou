using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Interfaces.Services;

public interface IClaimStatusService
{
    /// <summary>
    /// Moves the claim to <see cref="UpdateClaimStatusRequest.NewStatus"/> if the lifecycle and the claim's
    /// amounts allow it, and records the change in the claim history in the same transaction. The acting
    /// adjuster comes from <see cref="Interfaces.IUserContext"/>.
    /// </summary>
    /// <returns>
    /// The new status and row version; validation errors for a bad request or unknown actor; not found
    /// when the claim does not exist; a conflict for a disallowed transition, unmet amount requirements
    /// or a stale row version.
    /// </returns>
    Task<ServiceResult<ClaimStatusUpdateResult>> UpdateStatusAsync(
        Guid claimId,
        UpdateClaimStatusRequest request,
        CancellationToken cancellationToken = default);
}
