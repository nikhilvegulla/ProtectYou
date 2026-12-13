using System.Globalization;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Rules;

/// <summary>
/// Amount conditions a claim must meet before it may enter an approval or settlement status, so the
/// status always agrees with the claim's amounts:
/// <list type="bullet">
/// <item>Approved: ApprovedAmount is set, above zero and equal to EstimatedLiability.</item>
/// <item>PartiallyApproved: ApprovedAmount is set, above zero and lower than EstimatedLiability.</item>
/// <item>PartiallySettled: completed payments are above zero and below ApprovedAmount.</item>
/// <item>Settled: completed payments equal ApprovedAmount.</item>
/// </list>
/// Other statuses have no amount conditions. Lifecycle order is checked separately by
/// <see cref="ClaimStatusTransitions"/>. These statuses are set only by the approval and payment workflows,
/// which derive them from the amounts and check these conditions before writing, as an invariant.
/// </summary>
public static class ClaimStatusRequirements
{
    /// <param name="settledAmount">Sum of completed payments. Only read for PartiallySettled and Settled.</param>
    /// <returns>A description of the unmet condition, or <c>null</c> when the claim may enter the status.</returns>
    public static string? GetUnmetRequirement(Claim claim, ClaimStatus newStatus, decimal settledAmount)
    {
        ArgumentNullException.ThrowIfNull(claim);

        decimal? approved = claim.ApprovedAmount;

        switch (newStatus)
        {
            case ClaimStatus.Approved:
                if (approved is not > 0m)
                {
                    return "A claim can be Approved only after an approved amount above zero has been recorded.";
                }

                return approved == claim.EstimatedLiability
                    ? null
                    : $"A claim can be Approved only when the approved amount ({Format(approved)}) equals the " +
                      $"estimated liability ({Format(claim.EstimatedLiability)}). Use PartiallyApproved for a lower amount.";

            case ClaimStatus.PartiallyApproved:
                if (approved is not > 0m)
                {
                    return "A claim can be PartiallyApproved only after an approved amount above zero has been recorded.";
                }

                return approved < claim.EstimatedLiability
                    ? null
                    : $"A claim can be PartiallyApproved only when the approved amount ({Format(approved)}) is lower " +
                      $"than the estimated liability ({Format(claim.EstimatedLiability)}).";

            case ClaimStatus.PartiallySettled:
                if (approved is null)
                {
                    return "A claim can be PartiallySettled only after an approved amount has been recorded.";
                }

                return settledAmount > 0m && settledAmount < approved
                    ? null
                    : $"A claim can be PartiallySettled only when completed payments ({Format(settledAmount)}) are " +
                      $"above zero and below the approved amount ({Format(approved)}).";

            case ClaimStatus.Settled:
                if (approved is null)
                {
                    return "A claim can be Settled only after an approved amount has been recorded.";
                }

                return settledAmount == approved
                    ? null
                    : $"A claim can be Settled only when completed payments ({Format(settledAmount)}) equal the " +
                      $"approved amount ({Format(approved)}).";

            default:
                return null;
        }
    }

    private static string Format(decimal? amount) =>
        amount?.ToString("0.00", CultureInfo.InvariantCulture) ?? "none";
}
