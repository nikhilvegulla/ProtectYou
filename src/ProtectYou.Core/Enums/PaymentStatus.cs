namespace ProtectYou.Core.Enums;

/// <summary>
/// Stored as SMALLINT in dbo.ClaimPayment.PaymentStatus. Only <see cref="Completed"/> payments
/// count towards the settled amount.
/// </summary>
public enum PaymentStatus : short
{
    Pending = 1,
    Completed = 2,
    Failed = 3
}
