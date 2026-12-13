using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Rules;

/// <summary>
/// The claim lifecycle: which status may follow which. Enforced by the application before any status
/// change is written; the database does not check transitions.
/// </summary>
public static class ClaimStatusTransitions
{
    private static readonly IReadOnlyDictionary<ClaimStatus, ClaimStatus[]> AllowedNextStatuses =
        new Dictionary<ClaimStatus, ClaimStatus[]>
        {
            [ClaimStatus.Submitted] = [ClaimStatus.UnderReview],
            [ClaimStatus.UnderReview] =
            [
                ClaimStatus.PendingInformation,
                ClaimStatus.Approved,
                ClaimStatus.PartiallyApproved,
                ClaimStatus.Rejected
            ],
            [ClaimStatus.PendingInformation] = [ClaimStatus.UnderReview],
            [ClaimStatus.Approved] = [ClaimStatus.PartiallySettled, ClaimStatus.Settled],
            [ClaimStatus.PartiallyApproved] = [ClaimStatus.PartiallySettled, ClaimStatus.Settled],
            [ClaimStatus.PartiallySettled] = [ClaimStatus.Settled],
            [ClaimStatus.Rejected] = [],
            [ClaimStatus.Settled] = []
        };

    /// <summary>
    /// The statuses an adjuster may set directly (<c>POST /status</c>). The approval statuses are set only by the
    /// approval workflow and the settlement statuses only by payments, each together with the amounts that
    /// justify them; Submitted is only ever the initial status.
    /// </summary>
    public static IReadOnlyList<ClaimStatus> ManuallySettableStatuses { get; } =
        [ClaimStatus.UnderReview, ClaimStatus.PendingInformation, ClaimStatus.Rejected];

    public static bool IsManuallySettable(ClaimStatus status) => ManuallySettableStatuses.Contains(status);

    /// <returns>The statuses <paramref name="current"/> may move to; empty for terminal or unknown statuses.</returns>
    public static IReadOnlyList<ClaimStatus> GetAllowedNextStatuses(ClaimStatus current) =>
        AllowedNextStatuses.TryGetValue(current, out ClaimStatus[]? next) ? next : [];

    public static bool IsAllowed(ClaimStatus current, ClaimStatus next) =>
        GetAllowedNextStatuses(current).Contains(next);

    /// <summary>A terminal status allows no further transitions.</summary>
    public static bool IsTerminal(ClaimStatus status) => GetAllowedNextStatuses(status).Count == 0;
}
