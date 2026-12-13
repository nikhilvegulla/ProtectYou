using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>Number of claims in each status that match the filters, from one query.</summary>
public sealed class ClaimStatusCounts
{
    /// <summary>Claims matching the filters, across every status.</summary>
    public int TotalCount { get; init; }

    /// <summary>One entry per defined status, in enum order; a status with no claims has a count of 0.</summary>
    public IReadOnlyList<ClaimStatusCount> Counts { get; init; } = [];
}

public sealed class ClaimStatusCount
{
    public ClaimStatus Status { get; init; }

    public int Count { get; init; }
}
