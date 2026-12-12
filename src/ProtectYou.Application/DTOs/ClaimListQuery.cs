using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

/// <summary>
/// Query-string parameters for <c>GET /api/v1/claims</c>. Every filter is optional and filters are
/// combined with AND. Validated by <see cref="Validators.ClaimListQueryValidator"/>.
/// </summary>
public sealed class ClaimListQuery
{
    public const int DefaultPageNumber = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;
    public const int ClaimNumberMaxLength = 50;

    /// <summary>
    /// Development filter supplied by the client. Authentication is out of scope, so this narrows
    /// the list but does not restrict what the caller is allowed to see.
    /// </summary>
    public Guid? AdjusterId { get; set; }

    public ClaimStatus? ClaimStatus { get; set; }

    /// <summary>Inclusive lower bound on the incident date.</summary>
    public DateOnly? IncidentDateFrom { get; set; }

    /// <summary>Inclusive upper bound on the incident date.</summary>
    public DateOnly? IncidentDateTo { get; set; }

    /// <summary>
    /// Literal "contains" match on the claim number (wildcard characters are not special). Case
    /// sensitivity follows the database collation. Surrounding whitespace is ignored.
    /// </summary>
    public string? ClaimNumber { get; set; }

    public int PageNumber { get; set; } = DefaultPageNumber;

    public int PageSize { get; set; } = DefaultPageSize;
}
