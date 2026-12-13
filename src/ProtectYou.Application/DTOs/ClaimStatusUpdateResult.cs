using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Response of a successful status change.</summary>
public sealed class ClaimStatusUpdateResult
{
    public Guid ClaimId { get; init; }

    public ClaimStatus PreviousStatus { get; init; }

    public ClaimStatus Status { get; init; }

    /// <summary>UTC.</summary>
    public DateTime? UpdatedOn { get; init; }

    /// <summary>The claim's new concurrency token (base64 in JSON), for the client's next change.</summary>
    public byte[] RowVersion { get; init; } = [];
}
