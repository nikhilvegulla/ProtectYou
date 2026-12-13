using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Rules;

/// <summary>Settled and remaining amounts, derived from payments.</summary>
public static class ClaimSettlement
{
    /// <summary>Sum of completed payments. Pending and failed payments do not count.</summary>
    public static decimal CalculateSettledAmount(IEnumerable<ClaimPayment> payments)
    {
        ArgumentNullException.ThrowIfNull(payments);

        return payments
            .Where(payment => payment.PaymentStatus == PaymentStatus.Completed)
            .Sum(payment => payment.Amount);
    }

    /// <returns><c>ApprovedAmount - SettledAmount</c>, or <c>null</c> when nothing has been approved yet.</returns>
    public static decimal? CalculateRemainingAmount(decimal? approvedAmount, decimal settledAmount) =>
        approvedAmount - settledAmount;

    /// <summary>
    /// The status a payable claim should have for its completed payments: unchanged while nothing has been
    /// paid, PartiallySettled while completed payments are below the approved amount, and Settled once they
    /// reach it. Approval status and settlement status are never combined: once payments exist, the
    /// settlement status replaces the approval status.
    /// </summary>
    public static ClaimStatus GetSettlementStatus(ClaimStatus currentStatus, decimal approvedAmount, decimal settledAmount)
    {
        if (settledAmount <= 0m)
        {
            return currentStatus;
        }

        return settledAmount >= approvedAmount ? ClaimStatus.Settled : ClaimStatus.PartiallySettled;
    }
}
