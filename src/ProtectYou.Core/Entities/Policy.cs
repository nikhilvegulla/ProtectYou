using ProtectYou.Core.Enums;

namespace ProtectYou.Core.Entities;

public sealed class Policy
{
    public Guid PolicyId { get; set; }

    public DateOnly StartDate { get; set; }

    public Guid UserId { get; set; }

    public string PolicyNumber { get; set; } = string.Empty;

    public string PolicyName { get; set; } = string.Empty;

    public decimal CoverageAmount { get; set; }

    public DateOnly EndDate { get; set; }

    /// <summary>ISO 4217 code, for example <c>GBP</c>.</summary>
    public string CurrencyCode { get; set; } = string.Empty;

    public PolicyStatus PolicyStatus { get; set; }
}
