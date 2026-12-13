using System.Globalization;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Services;

/// <summary>
/// Builds audit entries in one format: statuses by name, amounts with two decimals in the invariant
/// culture, and an optional trimmed reason (blank stored as null).
/// </summary>
internal static class ClaimHistoryEntries
{
    public static ClaimHistory StatusChange(
        Guid claimId, ClaimStatus oldStatus, ClaimStatus newStatus, string? reason, Guid actingUserId) => new()
    {
        ClaimId = claimId,
        ActionTakenBy = actingUserId,
        FieldName = ClaimHistoryField.Status,
        OldValue = oldStatus.ToString(),
        NewValue = newStatus.ToString(),
        Reason = NormaliseText(reason)
    };

    public static ClaimHistory AmountChange(
        Guid claimId, ClaimHistoryField field, decimal? oldAmount, decimal? newAmount, string? reason, Guid actingUserId) => new()
    {
        ClaimId = claimId,
        ActionTakenBy = actingUserId,
        FieldName = field,
        OldValue = FormatAmount(oldAmount),
        NewValue = FormatAmount(newAmount),
        Reason = NormaliseText(reason)
    };

    public static ClaimHistory PaymentStatusChange(
        ClaimPayment payment, PaymentStatus oldStatus, string? reason, Guid actingUserId)
    {
        string reference = payment.PaymentReference is null ? string.Empty : $" {payment.PaymentReference}";
        string description = $"Payment{reference} of {FormatAmount(payment.Amount)} ({payment.PaymentId}).";
        string? note = NormaliseText(reason);

        return new ClaimHistory
        {
            ClaimId = payment.ClaimId,
            ActionTakenBy = actingUserId,
            FieldName = ClaimHistoryField.PaymentStatus,
            OldValue = oldStatus.ToString(),
            NewValue = payment.PaymentStatus.ToString(),
            Reason = note is null ? description : $"{description} {note}"
        };
    }

    public static string? FormatAmount(decimal? amount) =>
        amount?.ToString("0.00", CultureInfo.InvariantCulture);

    /// <returns>The trimmed text, or <c>null</c> when it is null or blank.</returns>
    public static string? NormaliseText(string? text)
    {
        string? trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
