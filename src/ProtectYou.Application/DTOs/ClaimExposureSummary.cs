namespace ProtectYou.Application.DTOs;

/// <summary>
/// Outstanding liability exposure of the open claims that match the filters, one entry per currency.
/// Amounts in different currencies are never added together.
/// </summary>
public sealed class ClaimExposureSummary
{
    /// <summary>One entry per policy currency that has at least one open claim, ordered by currency code.</summary>
    public IReadOnlyList<CurrencyExposure> Currencies { get; init; } = [];
}

/// <summary>Exposure figures for the open claims whose policy is in one currency.</summary>
public sealed class CurrencyExposure
{
    /// <summary>ISO 4217 code from the claim's policy.</summary>
    public string CurrencyCode { get; init; } = string.Empty;

    /// <summary>Claims in any status except Settled and Rejected.</summary>
    public int OpenClaimCount { get; init; }

    /// <summary>Sum of the estimated liability of the open claims.</summary>
    public decimal TotalEstimatedLiability { get; init; }

    /// <summary>
    /// Approved but not yet paid: approved amount minus completed payments, for claims that are Approved,
    /// PartiallyApproved or PartiallySettled. Pending and failed payments do not reduce it.
    /// </summary>
    public decimal ApprovedUnpaidAmount { get; init; }
}
