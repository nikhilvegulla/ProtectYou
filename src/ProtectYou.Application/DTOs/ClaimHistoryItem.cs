using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

public sealed class ClaimHistoryItem
{
    public Guid ClaimHistoryId { get; init; }

    public ClaimHistoryField FieldName { get; init; }

    public string? OldValue { get; init; }

    public string? NewValue { get; init; }

    public string? Reason { get; init; }

    /// <summary><c>null</c> for system-initiated changes.</summary>
    public Guid? ActionTakenBy { get; init; }

    /// <summary>UTC.</summary>
    public DateTime ActionTakenOn { get; init; }
}
