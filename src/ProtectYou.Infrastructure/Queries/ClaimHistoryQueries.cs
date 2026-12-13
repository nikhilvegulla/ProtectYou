namespace ProtectYou.Infrastructure.Queries;

internal static class ClaimHistoryQueries
{
    public const string GetByClaimId = """
        SELECT ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue, Reason, ActionTakenOn
        FROM dbo.ClaimHistory
        WHERE ClaimId = @ClaimId
        ORDER BY ActionTakenOn, ClaimHistoryId;
        """;

    public const string Insert = """
        INSERT INTO dbo.ClaimHistory (ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue, Reason)
        OUTPUT INSERTED.ActionTakenOn
        VALUES (@ClaimHistoryId, @ClaimId, @ActionTakenBy, @FieldName, @OldValue, @NewValue, @Reason);
        """;
}
