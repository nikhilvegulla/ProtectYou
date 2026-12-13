using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates the shape of a payment status change. Whether the payment can still change (it must be Pending)
/// and the approved-amount limit are checked by the service, inside the transaction.
/// </summary>
public sealed class UpdatePaymentStatusRequestValidator
{
    /// <returns>Errors keyed by field name; empty when the request is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(
        Guid claimId,
        Guid paymentId,
        UpdatePaymentStatusRequest request,
        Guid? actingUserId)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();
        errors.ClaimId(claimId);

        if (paymentId == Guid.Empty)
        {
            errors.Add("PaymentId", "PaymentId must not be an empty GUID.");
        }

        const string key = nameof(UpdatePaymentStatusRequest.PaymentStatus);

        if (request.PaymentStatus is not { } status)
        {
            errors.Add(key, "PaymentStatus is required.");
        }
        else if (!Enum.IsDefined(status))
        {
            errors.Add(key, $"'{(int)status}' is not a valid payment status.");
        }
        else if (!PaymentStatusTransitions.SettableStatuses.Contains(status))
        {
            errors.Add(key, $"A payment can only be changed to {string.Join(" or ", PaymentStatusTransitions.SettableStatuses)}; " +
                $"it cannot be set to {status}.");
        }

        errors.OptionalText(
            nameof(UpdatePaymentStatusRequest.PaymentReference), request.PaymentReference, RecordPaymentRequest.PaymentReferenceMaxLength);
        errors.OptionalText(nameof(UpdatePaymentStatusRequest.Reason), request.Reason, UpdatePaymentStatusRequest.ReasonMaxLength);
        errors.RowVersion(request.RowVersion);
        errors.ActingUser(actingUserId);

        return errors.Build();
    }
}
