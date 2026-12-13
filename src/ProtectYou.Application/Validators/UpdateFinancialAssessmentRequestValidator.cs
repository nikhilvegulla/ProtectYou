using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates the shape of a financial assessment. Whether the claim may be assessed depends on its
/// current state and is checked by the service.
/// </summary>
public sealed class UpdateFinancialAssessmentRequestValidator
{
    /// <returns>Errors keyed by field name; empty when the request is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(
        Guid claimId,
        UpdateFinancialAssessmentRequest request,
        Guid? actingUserId)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();
        errors.ClaimId(claimId);
        errors.Amount(nameof(UpdateFinancialAssessmentRequest.EstimatedLiability), request.EstimatedLiability, required: true, allowZero: true);
        errors.Amount(nameof(UpdateFinancialAssessmentRequest.RepairerEstimateAmount), request.RepairerEstimateAmount, required: false, allowZero: true);
        errors.RowVersion(request.RowVersion);
        errors.ActingUser(actingUserId);

        return errors.Build();
    }
}
