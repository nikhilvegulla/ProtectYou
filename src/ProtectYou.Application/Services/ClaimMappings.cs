using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Services;

/// <summary>Entity-to-DTO mappings shared by the claim services.</summary>
internal static class ClaimMappings
{
    public static ClaimPaymentItem ToPaymentItem(ClaimPayment payment) => new()
    {
        PaymentId = payment.PaymentId,
        Amount = payment.Amount,
        PaymentStatus = payment.PaymentStatus,
        PaymentDate = payment.PaymentDate,
        PaymentReference = payment.PaymentReference,
        CreatedOn = payment.CreatedOn
    };

    public static ClaimHistoryItem ToHistoryItem(ClaimHistory entry) => new()
    {
        ClaimHistoryId = entry.ClaimHistoryId,
        FieldName = entry.FieldName,
        OldValue = entry.OldValue,
        NewValue = entry.NewValue,
        Reason = entry.Reason,
        ActionTakenBy = entry.ActionTakenBy,
        ActionTakenOn = entry.ActionTakenOn
    };
}
