namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.ClaimHistory. FieldName is the SMALLINT value, not the enum name.</summary>
internal sealed class DbClaimHistory
{
    public Guid ClaimHistoryId { get; set; }

    public Guid ClaimId { get; set; }

    public Guid? ActionTakenBy { get; set; }

    public short FieldName { get; set; }

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }

    public string? Reason { get; set; }

    public DateTime ActionTakenOn { get; set; }
}
