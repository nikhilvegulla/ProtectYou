using System.Data;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Rules;
using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Services;

public sealed class ClaimDetailsService : IClaimDetailsService
{
    private readonly IUnitOfWork _unitOfWork;

    public ClaimDetailsService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ServiceResult<ClaimDetails>> GetClaimDetailsAsync(
        Guid claimId,
        CancellationToken cancellationToken = default)
    {
        if (claimId == Guid.Empty)
        {
            return ServiceResult<ClaimDetails>.Invalid("ClaimId", "ClaimId must not be an empty GUID.");
        }

        // SNAPSHOT: every query below sees the committed data as of the first read, so the claim, its
        // payments and its history always agree (a payment committed meanwhile is either fully in the response
        // or not at all). Snapshot reads take no shared locks, so they neither wait for nor block the payment
        // and claim writers. Requires ALLOW_SNAPSHOT_ISOLATION on the database (script 010).
        return await _unitOfWork.ExecuteInTransactionAsync(
            () => ReadDetailsAsync(claimId, cancellationToken),
            cancellationToken,
            IsolationLevel.Snapshot);
    }

    /// <summary>A fixed number of single-key lookups (no per-row queries), one after another on the shared connection.</summary>
    private async Task<ServiceResult<ClaimDetails>> ReadDetailsAsync(Guid claimId, CancellationToken cancellationToken)
    {
        Claim? claim = await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken);

        if (claim is null)
        {
            return ServiceResult<ClaimDetails>.NotFound(ClaimErrors.NotFound(claimId));
        }

        User? claimant = await _unitOfWork.Users.GetByIdAsync(claim.ClaimedBy, cancellationToken);
        User? adjuster = await _unitOfWork.Users.GetByIdAsync(claim.AdjusterId, cancellationToken);
        Policy? policy = await _unitOfWork.Policies.GetByIdAsync(claim.PolicyId, cancellationToken);
        IReadOnlyList<ClaimPayment> payments = await _unitOfWork.ClaimPayments.GetByClaimIdAsync(claimId, cancellationToken);
        IReadOnlyList<Document> documents = await _unitOfWork.Documents.GetByClaimIdAsync(claimId, cancellationToken);
        IReadOnlyList<ClaimHistory> history = await _unitOfWork.ClaimHistory.GetByClaimIdAsync(claimId, cancellationToken);

        decimal settledAmount = ClaimSettlement.CalculateSettledAmount(payments);

        var details = new ClaimDetails
        {
            ClaimId = claim.ClaimId,
            ClaimNumber = claim.ClaimNumber,
            Status = claim.Status,
            ClaimedAmount = claim.ClaimedAmount,
            EstimatedLiability = claim.EstimatedLiability,
            ApprovedAmount = claim.ApprovedAmount,
            RepairerEstimateAmount = claim.RepairerEstimateAmount,
            IncidentDate = claim.IncidentDate,
            Description = claim.Description,
            CreatedOn = claim.CreatedOn,
            UpdatedOn = claim.UpdatedOn,
            RowVersion = claim.RowVersion,
            Claimant = ToUserSummary(claimant),
            Adjuster = ToUserSummary(adjuster),
            Policy = ToPolicySummary(policy),
            PaymentSummary = new ClaimPaymentSummary
            {
                SettledAmount = settledAmount,
                RemainingAmount = ClaimSettlement.CalculateRemainingAmount(claim.ApprovedAmount, settledAmount),
                Payments = payments.Select(ClaimMappings.ToPaymentItem).ToList()
            },
            Documents = documents.Select(ToDocumentItem).ToList(),
            // The repository returns history oldest first; the workbench shows the latest change first.
            History = history.Reverse().Select(ClaimMappings.ToHistoryItem).ToList()
        };

        return ServiceResult<ClaimDetails>.Success(details);
    }

    public async Task<ServiceResult<IReadOnlyList<ClaimHistoryItem>>> GetHistoryAsync(
        Guid claimId,
        CancellationToken cancellationToken = default)
    {
        if (claimId == Guid.Empty)
        {
            return ServiceResult<IReadOnlyList<ClaimHistoryItem>>.Invalid("ClaimId", "ClaimId must not be an empty GUID.");
        }

        if (await _unitOfWork.Claims.GetByIdAsync(claimId, cancellationToken) is null)
        {
            return ServiceResult<IReadOnlyList<ClaimHistoryItem>>.NotFound(ClaimErrors.NotFound(claimId));
        }

        IReadOnlyList<ClaimHistory> history = await _unitOfWork.ClaimHistory.GetByClaimIdAsync(claimId, cancellationToken);

        // The repository returns history oldest first; the audit view shows the latest change first.
        return ServiceResult<IReadOnlyList<ClaimHistoryItem>>.Success(
            history.Reverse().Select(ClaimMappings.ToHistoryItem).ToList());
    }

    private static ClaimUserSummary? ToUserSummary(User? user) => user is null
        ? null
        : new ClaimUserSummary { UserId = user.UserId, Name = user.Name, Email = user.Email };

    private static ClaimPolicySummary? ToPolicySummary(Policy? policy) => policy is null
        ? null
        : new ClaimPolicySummary
        {
            PolicyId = policy.PolicyId,
            PolicyNumber = policy.PolicyNumber,
            PolicyName = policy.PolicyName,
            CoverageAmount = policy.CoverageAmount,
            CurrencyCode = policy.CurrencyCode,
            PolicyStatus = policy.PolicyStatus
        };

    private static ClaimDocumentItem ToDocumentItem(Document document) => new()
    {
        DocumentId = document.DocumentId,
        FileName = document.FileName,
        ContentType = document.ContentType,
        FileSize = document.FileSize,
        UploadedBy = document.UploadedBy,
        UploadedOn = document.UploadedOn
    };
}
