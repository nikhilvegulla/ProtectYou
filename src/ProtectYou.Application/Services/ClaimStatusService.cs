using ProtectYou.Application.Common;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Errors;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Services;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Services;

public sealed class ClaimStatusService : IClaimStatusService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUserContext _userContext;
    private readonly UpdateClaimStatusRequestValidator _validator;

    public ClaimStatusService(
        IUnitOfWork unitOfWork,
        IUserContext userContext,
        UpdateClaimStatusRequestValidator validator)
    {
        _unitOfWork = unitOfWork;
        _userContext = userContext;
        _validator = validator;
    }

    public async Task<ServiceResult<ClaimStatusUpdateResult>> UpdateStatusAsync(
        Guid claimId,
        UpdateClaimStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? actingUserId = _userContext.UserId;
        IReadOnlyDictionary<string, string[]> errors = _validator.Validate(claimId, request, actingUserId);

        if (errors.Count > 0)
        {
            return ServiceResult<ClaimStatusUpdateResult>.Invalid(errors);
        }

        if (!await ActingAdjuster.IsValidAsync(_unitOfWork, actingUserId!.Value, cancellationToken))
        {
            return ActingAdjuster.Invalid<ClaimStatusUpdateResult>();
        }

        return await _unitOfWork.ExecuteInTransactionAsync(
            () => ChangeStatusInTransactionAsync(claimId, request, actingUserId.Value, cancellationToken),
            cancellationToken);
    }

    private async Task<ServiceResult<ClaimStatusUpdateResult>> ChangeStatusInTransactionAsync(
        Guid claimId,
        UpdateClaimStatusRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken)
    {
        Claim? claim = await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<ClaimStatusUpdateResult>.NotFound(ClaimErrors.NotFound(claimId));
        }

        // Checked before the transition rules: if the client's copy is stale, it chose the new status
        // from a state the claim is no longer in.
        if (!claim.RowVersion.AsSpan().SequenceEqual(request.RowVersion))
        {
            return ServiceResult<ClaimStatusUpdateResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        ClaimStatus previousStatus = claim.Status;
        ClaimStatus newStatus = request.NewStatus!.Value;

        if (!ClaimStatusTransitions.IsAllowed(previousStatus, newStatus))
        {
            return ServiceResult<ClaimStatusUpdateResult>.Conflict(
                ClaimErrors.InvalidTransition(previousStatus, newStatus));
        }

        // The validator only lets through UnderReview, PendingInformation and Rejected, which carry no amount
        // conditions; the approval and settlement statuses are set by their own workflows.
        claim.Status = newStatus;

        // The update only applies if the row version still matches, which also covers a change made
        // between the read above and this write.
        if (!await _unitOfWork.Claims.UpdateAsync(claim, cancellationToken))
        {
            return ServiceResult<ClaimStatusUpdateResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        await _unitOfWork.ClaimHistory.CreateAsync(
            ClaimHistoryEntries.StatusChange(claimId, previousStatus, newStatus, request.Reason, actingUserId),
            cancellationToken);

        return ServiceResult<ClaimStatusUpdateResult>.Success(new ClaimStatusUpdateResult
        {
            ClaimId = claimId,
            PreviousStatus = previousStatus,
            Status = newStatus,
            UpdatedOn = claim.UpdatedOn,
            RowVersion = claim.RowVersion
        });
    }
}
