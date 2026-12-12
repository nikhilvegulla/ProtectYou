namespace ProtectYou.Core.Enums;

/// <summary>
/// Stored as SMALLINT in dbo.Claim.Status. Values are persisted, so existing numbers must not change.
/// </summary>
public enum ClaimStatus : short
{
    Submitted = 1,
    UnderReview = 2,
    PendingInformation = 3,
    Approved = 4,
    PartiallyApproved = 5,
    Rejected = 6,
    PartiallySettled = 7,
    Settled = 8
}
