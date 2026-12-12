using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>
/// Validated, normalised claim-list filters passed to the repository. Built only by the claim
/// service after <see cref="ClaimListQuery"/> has passed validation.
/// </summary>
public sealed class ClaimListCriteria
{
    public Guid? AdjusterId { get; init; }

    public ClaimStatus? Status { get; init; }

    public DateOnly? IncidentDateFrom { get; init; }

    public DateOnly? IncidentDateTo { get; init; }

    /// <summary>Trimmed claim-number search text, or <c>null</c> when no search was requested.</summary>
    public string? ClaimNumberSearch { get; init; }

    /// <summary>1-based page number.</summary>
    public int PageNumber { get; init; }

    public int PageSize { get; init; }

    /// <summary>
    /// Rows to skip. Computed as <see cref="long"/> because a large page number multiplied by the
    /// page size overflows <see cref="int"/>.
    /// </summary>
    public long Offset => ((long)PageNumber - 1) * PageSize;
}
