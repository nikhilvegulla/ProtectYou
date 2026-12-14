using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Mappings;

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

    /// <summary>Document metadata for clients. The storage key and stored file name are never exposed.</summary>
    public static ClaimDocumentItem ToDocumentItem(Document document) => new()
    {
        DocumentId = document.DocumentId,
        FileName = document.FileName,
        ContentType = document.ContentType,
        FileSize = document.FileSize,
        UploadedBy = document.UploadedBy,
        UploadedOn = document.UploadedOn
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
