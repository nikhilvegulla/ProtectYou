using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates the shape of a status-change request. Whether the transition is allowed depends on the
/// claim's current state and is checked by the service, not here.
/// </summary>
public sealed class UpdateClaimStatusRequestValidator
{
    /// <summary>Error key for a missing or unusable acting-user identity.</summary>
    public const string ActingUserIdKey = ValidationErrorBuilder.ActingUserIdKey;

    /// <summary>Length of a SQL Server ROWVERSION value.</summary>
    public const int RowVersionLength = ValidationErrorBuilder.RowVersionLength;

    /// <returns>Errors keyed by field name; empty when the request is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(Guid claimId, UpdateClaimStatusRequest request, Guid? actingUserId)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new ValidationErrorBuilder();
        errors.ClaimId(claimId);

        if (request.NewStatus is not { } newStatus)
        {
            errors.Add(nameof(UpdateClaimStatusRequest.NewStatus), "NewStatus is required.");
        }
        else if (!Enum.IsDefined(newStatus))
        {
            errors.Add(nameof(UpdateClaimStatusRequest.NewStatus), $"'{(int)newStatus}' is not a valid claim status.");
        }
        else if (!ClaimStatusTransitions.IsManuallySettable(newStatus))
        {
            errors.Add(nameof(UpdateClaimStatusRequest.NewStatus), NotManuallySettableMessage(newStatus));
        }

        errors.RowVersion(request.RowVersion);
        errors.OptionalText(nameof(UpdateClaimStatusRequest.Reason), request.Reason, UpdateClaimStatusRequest.ReasonMaxLength);
        errors.ActingUser(actingUserId);

        return errors.Build();
    }

    private static string NotManuallySettableMessage(ClaimStatus status)
    {
        string allowed = string.Join(", ", ClaimStatusTransitions.ManuallySettableStatuses);

        return status switch
        {
            ClaimStatus.Approved or ClaimStatus.PartiallyApproved =>
                $"{status} is set only by approving the claim (POST /api/v1/claims/{{claimId}}/approval). This endpoint accepts {allowed}.",
            ClaimStatus.PartiallySettled or ClaimStatus.Settled =>
                $"{status} is set only by recording payments (POST /api/v1/claims/{{claimId}}/payments). This endpoint accepts {allowed}.",
            _ => $"{status} cannot be set through this endpoint. It accepts {allowed}."
        };
    }
}
