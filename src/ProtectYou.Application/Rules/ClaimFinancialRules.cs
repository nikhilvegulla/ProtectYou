using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Rules;

/// <summary>
/// Which claim statuses allow a financial assessment, an approval or a payment, and which status an
/// approval results in.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>
/// Assessment: UnderReview and PendingInformation, the review states. A Submitted claim must first be
/// taken into review. Once approved, the estimated liability is fixed, because Approved and
/// PartiallyApproved are defined by comparing it with the approved amount. Rejected and Settled are terminal.
/// </item>
/// <item>Approval: wherever the lifecycle allows Approved and PartiallyApproved next, that is UnderReview.</item>
/// <item>
/// Payment: Approved, PartiallyApproved and PartiallySettled. Not before approval (nothing to pay against),
/// not Rejected, and not Settled (the approved amount has been paid in full).
/// </item>
/// </list>
/// </remarks>
public static class ClaimFinancialRules
{
    public static IReadOnlyList<ClaimStatus> AssessableStatuses { get; } =
        [ClaimStatus.UnderReview, ClaimStatus.PendingInformation];

    public static IReadOnlyList<ClaimStatus> PayableStatuses { get; } =
        [ClaimStatus.Approved, ClaimStatus.PartiallyApproved, ClaimStatus.PartiallySettled];

    public static bool CanAssess(ClaimStatus status) => AssessableStatuses.Contains(status);

    public static bool CanApprove(ClaimStatus status) =>
        ClaimStatusTransitions.IsAllowed(status, ClaimStatus.Approved) &&
        ClaimStatusTransitions.IsAllowed(status, ClaimStatus.PartiallyApproved);

    public static bool CanReceivePayments(ClaimStatus status) => PayableStatuses.Contains(status);

    /// <summary>
    /// Approved when the approved amount equals the estimated liability, PartiallyApproved when it is lower.
    /// The caller has already checked that it is above zero and not above the liability.
    /// </summary>
    public static ClaimStatus GetApprovalStatus(decimal approvedAmount, decimal estimatedLiability) =>
        approvedAmount == estimatedLiability ? ClaimStatus.Approved : ClaimStatus.PartiallyApproved;
}
