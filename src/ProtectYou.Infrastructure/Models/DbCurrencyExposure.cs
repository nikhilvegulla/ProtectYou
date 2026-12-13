namespace ProtectYou.Infrastructure.Models;

/// <summary>One row of <c>ClaimQueries.ExposureByCurrency</c>.</summary>
internal sealed class DbCurrencyExposure
{
    public string CurrencyCode { get; set; } = string.Empty;

    public int OpenClaimCount { get; set; }

    public decimal TotalEstimatedLiability { get; set; }

    public decimal ApprovedUnpaidAmount { get; set; }
}
