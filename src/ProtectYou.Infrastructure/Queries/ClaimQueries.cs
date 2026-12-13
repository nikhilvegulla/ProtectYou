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

    /// <summary>
    /// UPDLOCK takes an update lock that is held until the transaction ends (unlike a shared lock); ROWLOCK
    /// keeps it to the one claim row. Update locks are incompatible with each other, so a second reader waits
    /// rather than both reading and then deadlocking when they convert to exclusive locks.
    /// </summary>
    public const string GetByIdForUpdate = $"""
        {SelectClaim} WITH (UPDLOCK, ROWLOCK)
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

    /// <summary>
    /// Optional filters shared by <see cref="CountClaims"/> and <see cref="SearchClaims"/>; a NULL
    /// parameter disables its filter. @ClaimNumberPattern must already be LIKE-escaped with '\'.
    /// </summary>
    private const string SearchFilter = """
        WHERE (@AdjusterId IS NULL OR AdjusterId = @AdjusterId)
          AND (@Status IS NULL OR Status = @Status)
          AND (@IncidentDateFrom IS NULL OR IncidentDate >= @IncidentDateFrom)
          AND (@IncidentDateTo IS NULL OR IncidentDate <= @IncidentDateTo)
          AND (@ClaimNumberPattern IS NULL OR ClaimNumber LIKE @ClaimNumberPattern ESCAPE '\')
        """;

    // OPTION (RECOMPILE) builds a plan for the filters actually supplied, so a supplied
    // AdjusterId or Status can use its index instead of a plan cached for "no filters".
    public const string CountClaims = $"""
        SELECT COUNT(*)
        FROM dbo.Claim
        {SearchFilter}
        OPTION (RECOMPILE);
        """;

    public const string SearchClaims = $"""
        SELECT ClaimId, ClaimNumber, Status, ClaimedAmount, PolicyId, IncidentDate, CreatedOn,
               AdjusterId, ClaimedBy, EstimatedLiability, ApprovedAmount
        FROM dbo.Claim
        {SearchFilter}
        ORDER BY CreatedOn DESC, ClaimNumber DESC
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        OPTION (RECOMPILE);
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
