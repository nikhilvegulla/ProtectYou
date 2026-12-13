using ProtectYou.Application.Rules;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Services;

/// <summary>
/// The last check before the approval and payment workflows write a status they derived: the change must be
/// in the claim lifecycle and the claim's amounts must satisfy <see cref="ClaimStatusRequirements"/>. Both
/// workflows derive the status from the amounts, so this never fails for valid data; if it does, the rules
/// have drifted apart and the transaction is rolled back rather than an inconsistent status being saved.
/// </summary>
internal static class ClaimStatusInvariant
{
    /// <param name="claim">The claim with its new status and amounts already set.</param>
    /// <param name="settledAmount">The claim's completed-payment total after the change.</param>
    /// <exception cref="InvalidOperationException">The new status would contradict the lifecycle or the amounts.</exception>
    public static void Ensure(Claim claim, ClaimStatus previousStatus, decimal settledAmount)
    {
        if (claim.Status == previousStatus)
        {
            return;
        }

        if (!ClaimStatusTransitions.IsAllowed(previousStatus, claim.Status))
        {
            throw new InvalidOperationException(
                $"Claim '{claim.ClaimId}': {previousStatus} -> {claim.Status} is not in the claim lifecycle.");
        }

        string? unmet = ClaimStatusRequirements.GetUnmetRequirement(claim, claim.Status, settledAmount);

        if (unmet is not null)
        {
            throw new InvalidOperationException($"Claim '{claim.ClaimId}': {unmet}");
        }
    }
}
