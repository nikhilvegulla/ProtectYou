namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.Policy. PolicyStatus is the SMALLINT value, not the enum name.</summary>
internal sealed class DbPolicy
{
    public Guid PolicyId { get; set; }

    public DateOnly StartDate { get; set; }

    public Guid UserId { get; set; }

    public string PolicyNumber { get; set; } = string.Empty;

    public string PolicyName { get; set; } = string.Empty;

    public decimal CoverageAmount { get; set; }

    public DateOnly EndDate { get; set; }

    public string CurrencyCode { get; set; } = string.Empty;

    public short PolicyStatus { get; set; }
}
