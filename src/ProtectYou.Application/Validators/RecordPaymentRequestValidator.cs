using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates the shape of a payment. The approved-amount limit and the claim's status are checked by
/// the service, inside the transaction that records the payment.
/// </summary>
public sealed class RecordPaymentRequestValidator
{
    /// <summary>Error key for the <c>Idempotency-Key</c> header.</summary>
    public const string IdempotencyKeyKey = "IdempotencyKey";

    public const int IdempotencyKeyMaxLength = 100;

    /// <param name="idempotencyKey">The optional <c>Idempotency-Key</c> header; <c>null</c> when not sent.</param>
    /// <returns>Errors keyed by field name; empty when the request is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(
        Guid claimId,
        RecordPaymentRequest request,
        Guid? actingUserId,
        string? idempotencyKey = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();
        errors.ClaimId(claimId);
        errors.Amount(nameof(RecordPaymentRequest.Amount), request.Amount, required: true, allowZero: false);

        if (request.PaymentStatus is not { } paymentStatus)
        {
            errors.Add(nameof(RecordPaymentRequest.PaymentStatus), "PaymentStatus is required.");
        }
        else if (!Enum.IsDefined(paymentStatus))
        {
            errors.Add(nameof(RecordPaymentRequest.PaymentStatus), $"'{(int)paymentStatus}' is not a valid payment status.");
        }

        errors.OptionalText(
            nameof(RecordPaymentRequest.PaymentReference), request.PaymentReference, RecordPaymentRequest.PaymentReferenceMaxLength);
        errors.RowVersion(request.RowVersion);
        errors.ActingUser(actingUserId);

        // Keys are opaque and compared exactly, so they are not trimmed: only visible ASCII is allowed, which
        // also rules out surrounding whitespace. A client typically sends a new GUID per payment.
        if (idempotencyKey is not null &&
            (idempotencyKey.Length is 0 or > IdempotencyKeyMaxLength || idempotencyKey.Any(c => c is < '!' or > '~')))
        {
            errors.Add(
                IdempotencyKeyKey,
                $"The Idempotency-Key header must be 1 to {IdempotencyKeyMaxLength} visible ASCII characters (no spaces).");
        }

        return errors.Build();
    }
}
