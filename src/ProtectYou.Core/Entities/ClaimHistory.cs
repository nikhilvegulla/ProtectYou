using ProtectYou.Core.Enums;

namespace ProtectYou.Core.Entities;

public sealed class ClaimHistory
{
    public Guid ClaimHistoryId { get; set; }

    public Guid ClaimId { get; set; }

    /// <summary>The acting user, or <c>null</c> for system-initiated changes.</summary>
    public Guid? ActionTakenBy { get; set; }

    public ClaimHistoryField FieldName { get; set; }

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }

    /// <summary>Optional explanation supplied by the acting user.</summary>
    public string? Reason { get; set; }

    /// <summary>UTC. Set by the database when the entry is created.</summary>
    public DateTime ActionTakenOn { get; set; }
}
