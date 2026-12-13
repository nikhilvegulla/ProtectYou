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
    /// Optional filters shared by <see cref="CountClaims"/>, <see cref="CountClaimsByStatus"/>,
    /// <see cref="ExposureByCurrency"/> and <see cref="SearchClaims"/>; a NULL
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

    // Called with @Status = NULL: the counts are broken down by status, so filtering on it would hide the others.
    public const string CountClaimsByStatus = $"""
        SELECT Status, COUNT(*) AS ClaimCount
        FROM dbo.Claim
        {SearchFilter}
        GROUP BY Status
        OPTION (RECOMPILE);
        """;

    // Open claims (not Settled or Rejected) are filtered from dbo.Claim alone with the shared filter (@Status NULL),
    // then joined to their policy for the currency. Completed payments are summed per claim; pending and failed
    // payments do not reduce the approved-but-unpaid amount. Grouped by currency: amounts are never summed across currencies.
    public const string ExposureByCurrency = $"""
        SELECT policy.CurrencyCode,
               COUNT(*) AS OpenClaimCount,
               SUM(open_claim.EstimatedLiability) AS TotalEstimatedLiability,
               SUM(CASE WHEN open_claim.Status IN (@Approved, @PartiallyApproved, @PartiallySettled)
                        THEN COALESCE(open_claim.ApprovedAmount, 0) - COALESCE(paid.CompletedAmount, 0)
                        ELSE 0 END) AS ApprovedUnpaidAmount
        FROM (
            SELECT ClaimId, Status, PolicyId, EstimatedLiability, ApprovedAmount
            FROM dbo.Claim
            {SearchFilter}
              AND Status NOT IN (@Settled, @Rejected)
        ) AS open_claim
        INNER JOIN dbo.Policy AS policy ON policy.PolicyId = open_claim.PolicyId
        OUTER APPLY (
            SELECT SUM(payment.Amount) AS CompletedAmount
            FROM dbo.ClaimPayment AS payment
            WHERE payment.ClaimId = open_claim.ClaimId
              AND payment.PaymentStatus = @Completed
        ) AS paid
        GROUP BY policy.CurrencyCode
        ORDER BY policy.CurrencyCode
        OPTION (RECOMPILE);
        """;

    // The page is selected from dbo.Claim alone (same filter and order as before); only those rows are then
    // joined to the adjuster, claimant and policy for display. The foreign keys are NOT NULL, so the joins are inner.
    public const string SearchClaims = $"""
        SELECT page.ClaimId, page.ClaimNumber, page.Status, page.ClaimedAmount, page.PolicyId, page.IncidentDate,
               page.CreatedOn, page.AdjusterId, page.ClaimedBy, page.EstimatedLiability, page.ApprovedAmount,
               adjuster.Name AS AdjusterName, claimant.Name AS ClaimantName,
               policy.PolicyNumber, policy.CurrencyCode
        FROM (
            SELECT ClaimId, ClaimNumber, Status, ClaimedAmount, PolicyId, IncidentDate, CreatedOn,
                   AdjusterId, ClaimedBy, EstimatedLiability, ApprovedAmount
            FROM dbo.Claim
            {SearchFilter}
            ORDER BY CreatedOn DESC, ClaimNumber DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
        ) AS page
        INNER JOIN dbo.[User] AS adjuster ON adjuster.UserId = page.AdjusterId
        INNER JOIN dbo.[User] AS claimant ON claimant.UserId = page.ClaimedBy
        INNER JOIN dbo.Policy AS policy ON policy.PolicyId = page.PolicyId
        ORDER BY page.CreatedOn DESC, page.ClaimNumber DESC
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
