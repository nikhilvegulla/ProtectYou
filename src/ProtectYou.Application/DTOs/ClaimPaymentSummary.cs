namespace ProtectYou.Application.DTOs;

public sealed class ClaimPaymentSummary
{
    /// <summary>Sum of completed payments only.</summary>
    public decimal SettledAmount { get; init; }

    /// <summary><c>ApprovedAmount - SettledAmount</c>; <c>null</c> when no amount has been approved.</summary>
    public decimal? RemainingAmount { get; init; }

    /// <summary>Every payment regardless of status, oldest first.</summary>
    public IReadOnlyList<ClaimPaymentItem> Payments { get; init; } = [];
}
