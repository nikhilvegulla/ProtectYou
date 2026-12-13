using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates the shape of an approval. The limits that depend on the claim (estimated liability,
/// claimed amount, current status) are checked by the service.
/// </summary>
public sealed class ApproveClaimRequestValidator
{
    /// <returns>Errors keyed by field name; empty when the request is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(Guid claimId, ApproveClaimRequest request, Guid? actingUserId)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();
        errors.ClaimId(claimId);
        errors.Amount(nameof(ApproveClaimRequest.ApprovedAmount), request.ApprovedAmount, required: true, allowZero: false);
        errors.OptionalText(nameof(ApproveClaimRequest.Reason), request.Reason, ApproveClaimRequest.ReasonMaxLength);
        errors.RowVersion(request.RowVersion);
        errors.ActingUser(actingUserId);

        return errors.Build();
    }
}
