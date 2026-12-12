namespace ProtectYou.Infrastructure.Queries;

internal static class ClaimQueries
{
    private const string SelectClaim = """
        SELECT ClaimId, ClaimNumber, ClaimedBy, Status, ClaimedAmount, PolicyId, IncidentDate, Description,
               CreatedOn, AdjusterId, EstimatedLiability, UpdatedOn, ApprovedAmount, RepairerEstimateAmount, RowVersion
        FROM dbo.Claim
        """;

    public const string GetById = $"""
        {SelectClaim}
        WHERE ClaimId = @ClaimId;
        """;

    public const string GetByClaimNumber = $"""
        {SelectClaim}
        WHERE ClaimNumber = @ClaimNumber;
        """;

    public const string GetByAdjuster = $"""
        {SelectClaim}
        WHERE AdjusterId = @AdjusterId
        ORDER BY CreatedOn DESC, ClaimNumber;
        """;

    public const string GetByStatus = $"""
        {SelectClaim}
        WHERE Status = @Status
        ORDER BY CreatedOn DESC, ClaimNumber;
        """;

    public const string Insert = """
        INSERT INTO dbo.Claim
            (ClaimId, ClaimNumber, ClaimedBy, Status, ClaimedAmount, PolicyId, IncidentDate, Description,
             CreatedOn, AdjusterId, EstimatedLiability, ApprovedAmount, RepairerEstimateAmount)
        OUTPUT INSERTED.CreatedOn, INSERTED.RowVersion
        VALUES
            (@ClaimId, @ClaimNumber, @ClaimedBy, @Status, @ClaimedAmount, @PolicyId, @IncidentDate, @Description,
             SYSUTCDATETIME(), @AdjusterId, @EstimatedLiability, @ApprovedAmount, @RepairerEstimateAmount);
        """;

    /// <summary>Updates only the mutable fields, and only if the row version still matches.</summary>
    public const string Update = """
        UPDATE dbo.Claim
        SET Status = @Status,
            AdjusterId = @AdjusterId,
            EstimatedLiability = @EstimatedLiability,
            ApprovedAmount = @ApprovedAmount,
            RepairerEstimateAmount = @RepairerEstimateAmount,
            Description = @Description,
            UpdatedOn = SYSUTCDATETIME()
        OUTPUT INSERTED.UpdatedOn, INSERTED.RowVersion
        WHERE ClaimId = @ClaimId
          AND RowVersion = @RowVersion;
        """;
}
