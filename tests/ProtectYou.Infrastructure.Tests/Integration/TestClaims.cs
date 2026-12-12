using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>Committed parties (claimant, adjuster, policy) that test claims can reference.</summary>
public sealed record ClaimParties(Guid ClaimantId, Guid AdjusterId, Guid PolicyId)
{
    public static async Task<ClaimParties> CreateAsync(SqlServerDatabaseFixture database)
    {
        Guid claimantId = await database.InsertUserAsync(UserType.Claimant);
        Guid adjusterId = await database.InsertUserAsync(UserType.Adjuster);
        Guid policyId = await database.InsertPolicyAsync(claimantId);

        return new ClaimParties(claimantId, adjusterId, policyId);
    }

    public Claim NewClaim(
        decimal claimedAmount = 2_500.75m,
        decimal estimatedLiability = 2_000m,
        decimal? approvedAmount = null) => new()
    {
        ClaimNumber = $"CLM-{Guid.NewGuid():N}",
        ClaimedBy = ClaimantId,
        Status = ClaimStatus.Submitted,
        ClaimedAmount = claimedAmount,
        PolicyId = PolicyId,
        IncidentDate = new DateOnly(2026, 11, 3),
        Description = "Rear-end collision at junction.",
        AdjusterId = AdjusterId,
        EstimatedLiability = estimatedLiability,
        ApprovedAmount = approvedAmount,
        RepairerEstimateAmount = 1_850.40m
    };

    public ClaimHistory NewStatusHistory(Guid claimId, ClaimStatus oldStatus, ClaimStatus newStatus) => new()
    {
        ClaimId = claimId,
        ActionTakenBy = AdjusterId,
        FieldName = ClaimHistoryField.Status,
        OldValue = oldStatus.ToString(),
        NewValue = newStatus.ToString()
    };

    public Document NewDocument(Guid claimId) => new()
    {
        ClaimId = claimId,
        FileName = "damage photo.jpg",
        StoredFileName = $"{Guid.NewGuid():N}.jpg",
        ContentType = "image/jpeg",
        FileSize = 204_800,
        StoragePath = "claims/documents",
        UploadedBy = AdjusterId
    };
}
