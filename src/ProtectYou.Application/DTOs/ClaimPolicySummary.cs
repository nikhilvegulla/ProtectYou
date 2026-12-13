using ProtectYou.Core.Enums;

namespace ProtectYou.Application.DTOs;

public sealed class ClaimPolicySummary
{
    public Guid PolicyId { get; init; }

    public string PolicyNumber { get; init; } = string.Empty;

    public string PolicyName { get; init; } = string.Empty;

    public decimal CoverageAmount { get; init; }

    /// <summary>ISO 4217 code. The claim's amounts are in this currency.</summary>
    public string CurrencyCode { get; init; } = string.Empty;

    public PolicyStatus PolicyStatus { get; init; }
}
