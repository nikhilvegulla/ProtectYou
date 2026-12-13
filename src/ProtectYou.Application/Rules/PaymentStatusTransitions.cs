using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Rules;

/// <summary>
/// The payment lifecycle: a payment is recorded as Pending, Completed or Failed; a Pending payment can later
/// become Completed or Failed. Completed and Failed are terminal: nothing changes them, and nothing returns to
/// Pending. (Refunds or reversals would be new payments or a new status, not a change to a terminal one.)
/// </summary>
public static class PaymentStatusTransitions
{
    /// <summary>The statuses a payment can be moved to after it was recorded.</summary>
    public static IReadOnlyList<PaymentStatus> SettableStatuses { get; } = [PaymentStatus.Completed, PaymentStatus.Failed];

    public static bool IsTerminal(PaymentStatus status) => status is PaymentStatus.Completed or PaymentStatus.Failed;

    public static bool IsAllowed(PaymentStatus from, PaymentStatus to) =>
        from == PaymentStatus.Pending && SettableStatuses.Contains(to);
}
