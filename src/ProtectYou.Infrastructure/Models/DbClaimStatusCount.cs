namespace ProtectYou.Infrastructure.Models;

/// <summary>One row of <c>ClaimQueries.CountClaimsByStatus</c>.</summary>
internal sealed class DbClaimStatusCount
{
    public short Status { get; set; }

    public int ClaimCount { get; set; }
}
