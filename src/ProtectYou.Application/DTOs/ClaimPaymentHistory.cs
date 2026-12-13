namespace ProtectYou.Application.DTOs;

/// <summary>Response of <c>GET /api/v1/claims/{claimId}/payments</c>.</summary>
public sealed class ClaimPaymentHistory
{
    public Guid ClaimId { get; init; }

    /// <summary><c>null</c> when no amount has been approved.</summary>
    public decimal? ApprovedAmount { get; init; }

    /// <summary>Sum of completed payments only.</summary>
    public decimal SettledAmount { get; init; }

    /// <summary><c>ApprovedAmount - SettledAmount</c>; <c>null</c> when no amount has been approved.</summary>
    public decimal? RemainingAmount { get; init; }

    /// <summary>Every payment regardless of status, newest first.</summary>
    public IReadOnlyList<ClaimPaymentItem> Payments { get; init; } = [];
}
