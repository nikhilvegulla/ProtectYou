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

public sealed class ClaimFinancialService : IClaimFinancialService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUserContext _userContext;
    private readonly UpdateFinancialAssessmentRequestValidator _assessmentValidator;
    private readonly ApproveClaimRequestValidator _approvalValidator;

    public ClaimFinancialService(
        IUnitOfWork unitOfWork,
        IUserContext userContext,
        UpdateFinancialAssessmentRequestValidator assessmentValidator,
        ApproveClaimRequestValidator approvalValidator)
    {
        _unitOfWork = unitOfWork;
        _userContext = userContext;
        _assessmentValidator = assessmentValidator;
        _approvalValidator = approvalValidator;
    }

    public async Task<ServiceResult<ClaimFinancialAssessmentResult>> UpdateAssessmentAsync(
        Guid claimId,
        UpdateFinancialAssessmentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? actingUserId = _userContext.UserId;
        IReadOnlyDictionary<string, string[]> errors = _assessmentValidator.Validate(claimId, request, actingUserId);

        if (errors.Count > 0)
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.Invalid(errors);
        }

        if (!await ActingAdjuster.IsValidAsync(_unitOfWork, actingUserId!.Value, cancellationToken))
        {
            return ActingAdjuster.Invalid<ClaimFinancialAssessmentResult>();
        }

        return await _unitOfWork.ExecuteInTransactionAsync(
            () => AssessInTransactionAsync(claimId, request, actingUserId.Value, cancellationToken),
            cancellationToken);
    }

    public async Task<ServiceResult<ClaimApprovalResult>> ApproveAsync(
        Guid claimId,
        ApproveClaimRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Guid? actingUserId = _userContext.UserId;
        IReadOnlyDictionary<string, string[]> errors = _approvalValidator.Validate(claimId, request, actingUserId);

        if (errors.Count > 0)
        {
            return ServiceResult<ClaimApprovalResult>.Invalid(errors);
        }

        if (!await ActingAdjuster.IsValidAsync(_unitOfWork, actingUserId!.Value, cancellationToken))
        {
            return ActingAdjuster.Invalid<ClaimApprovalResult>();
        }

        return await _unitOfWork.ExecuteInTransactionAsync(
            () => ApproveInTransactionAsync(claimId, request, actingUserId.Value, cancellationToken),
            cancellationToken);
    }

    private async Task<ServiceResult<ClaimFinancialAssessmentResult>> AssessInTransactionAsync(
        Guid claimId,
        UpdateFinancialAssessmentRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken)
    {
        Claim? claim = await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.NotFound(ClaimErrors.NotFound(claimId));
        }

        if (!claim.RowVersion.AsSpan().SequenceEqual(request.RowVersion))
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        if (!ClaimFinancialRules.CanAssess(claim.Status))
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.Conflict(ClaimErrors.AssessmentNotAllowed(claim.Status));
        }

        decimal newLiability = request.EstimatedLiability!.Value;
        decimal? newRepairerEstimate = request.RepairerEstimateAmount;

        // A claim under review normally has no approved amount, but data entered outside the API may; the
        // approved amount must never exceed the liability (also a CHECK constraint).
        if (claim.ApprovedAmount is { } approvedAmount && newLiability < approvedAmount)
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.Conflict(
                ClaimErrors.LiabilityBelowApprovedAmount(newLiability, approvedAmount));
        }

        var changes = new List<ClaimHistory>();

        if (newLiability != claim.EstimatedLiability)
        {
            changes.Add(ClaimHistoryEntries.AmountChange(
                claimId, ClaimHistoryField.EstimatedLiability, claim.EstimatedLiability, newLiability, null, actingUserId));
        }

        if (newRepairerEstimate != claim.RepairerEstimateAmount)
        {
            changes.Add(ClaimHistoryEntries.AmountChange(
                claimId, ClaimHistoryField.RepairerEstimateAmount, claim.RepairerEstimateAmount, newRepairerEstimate, null, actingUserId));
        }

        // Re-sending the current assessment changes nothing and writes nothing.
        if (changes.Count == 0)
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.Success(ToAssessmentResult(claim));
        }

        claim.EstimatedLiability = newLiability;
        claim.RepairerEstimateAmount = newRepairerEstimate;

        if (!await _unitOfWork.Claims.UpdateAsync(claim, cancellationToken))
        {
            return ServiceResult<ClaimFinancialAssessmentResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        foreach (ClaimHistory change in changes)
        {
            await _unitOfWork.ClaimHistory.CreateAsync(change, cancellationToken);
        }

        return ServiceResult<ClaimFinancialAssessmentResult>.Success(ToAssessmentResult(claim));
    }

    private async Task<ServiceResult<ClaimApprovalResult>> ApproveInTransactionAsync(
        Guid claimId,
        ApproveClaimRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken)
    {
        Claim? claim = await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<ClaimApprovalResult>.NotFound(ClaimErrors.NotFound(claimId));
        }

        if (!claim.RowVersion.AsSpan().SequenceEqual(request.RowVersion))
        {
            return ServiceResult<ClaimApprovalResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        if (!ClaimFinancialRules.CanApprove(claim.Status))
        {
            return ServiceResult<ClaimApprovalResult>.Conflict(ClaimErrors.ApprovalNotAllowed(claim.Status));
        }

        if (claim.EstimatedLiability <= 0m)
        {
            return ServiceResult<ClaimApprovalResult>.Conflict(ClaimErrors.FinancialAssessmentRequired());
        }

        decimal approvedAmount = request.ApprovedAmount!.Value;

        if (approvedAmount > claim.EstimatedLiability)
        {
            return ServiceResult<ClaimApprovalResult>.Conflict(
                ClaimErrors.ApprovalExceedsLimit(approvedAmount, "estimated liability", claim.EstimatedLiability));
        }

        if (approvedAmount > claim.ClaimedAmount)
        {
            return ServiceResult<ClaimApprovalResult>.Conflict(
                ClaimErrors.ApprovalExceedsLimit(approvedAmount, "claimed amount", claim.ClaimedAmount));
        }

        ClaimStatus previousStatus = claim.Status;
        decimal? previousApprovedAmount = claim.ApprovedAmount;

        claim.ApprovedAmount = approvedAmount;
        claim.Status = ClaimFinancialRules.GetApprovalStatus(approvedAmount, claim.EstimatedLiability);
        ClaimStatusInvariant.Ensure(claim, previousStatus, settledAmount: 0m);

        if (!await _unitOfWork.Claims.UpdateAsync(claim, cancellationToken))
        {
            return ServiceResult<ClaimApprovalResult>.Conflict(ClaimErrors.ConcurrencyConflict(claimId));
        }

        await _unitOfWork.ClaimHistory.CreateAsync(
            ClaimHistoryEntries.AmountChange(
                claimId, ClaimHistoryField.ApprovedAmount, previousApprovedAmount, approvedAmount, request.Reason, actingUserId),
            cancellationToken);

        await _unitOfWork.ClaimHistory.CreateAsync(
            ClaimHistoryEntries.StatusChange(claimId, previousStatus, claim.Status, request.Reason, actingUserId),
            cancellationToken);

        return ServiceResult<ClaimApprovalResult>.Success(new ClaimApprovalResult
        {
            ClaimId = claimId,
            PreviousStatus = previousStatus,
            Status = claim.Status,
            ApprovedAmount = approvedAmount,
            EstimatedLiability = claim.EstimatedLiability,
            ClaimedAmount = claim.ClaimedAmount,
            UpdatedOn = claim.UpdatedOn,
            RowVersion = claim.RowVersion
        });
    }

    private static ClaimFinancialAssessmentResult ToAssessmentResult(Claim claim) => new()
    {
        ClaimId = claim.ClaimId,
        Status = claim.Status,
        ClaimedAmount = claim.ClaimedAmount,
        EstimatedLiability = claim.EstimatedLiability,
        RepairerEstimateAmount = claim.RepairerEstimateAmount,
        ApprovedAmount = claim.ApprovedAmount,
        UpdatedOn = claim.UpdatedOn,
        RowVersion = claim.RowVersion
    };
}
