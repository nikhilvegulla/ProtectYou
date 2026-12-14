using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Interfaces.Services;

/// <summary>Financial assessment and approval of a claim. The acting adjuster is the current user.</summary>
public interface IClaimFinancialService
{
    /// <summary>
    /// Replaces the claim's estimated liability and repairer estimate, recording each changed amount in
    /// the claim history, in one transaction guarded by the claim's row version.
    /// </summary>
    /// <returns>
    /// The updated assessment; validation errors; not found; or a conflict for a stale row version, a status
    /// that does not allow assessment, or a liability below the approved amount.
    /// </returns>
    Task<ServiceResult<ClaimFinancialAssessmentResult>> UpdateAssessmentAsync(
        Guid claimId,
        UpdateFinancialAssessmentRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records the approved amount and moves the claim to Approved (amount equals the estimated liability)
    /// or PartiallyApproved (lower), with history for both changes, in one transaction guarded by the
    /// claim's row version.
    /// </summary>
    /// <returns>
    /// The approval; validation errors; not found; or a conflict for a stale row version, a status that does
    /// not allow approval, a missing assessment, or an amount above the liability or the claimed amount.
    /// </returns>
    Task<ServiceResult<ClaimApprovalResult>> ApproveAsync(
        Guid claimId,
        ApproveClaimRequest request,
        CancellationToken cancellationToken = default);
}
