namespace ProtectYou.Core.Enums;

/// <summary>Stored as SMALLINT in dbo.Policy.PolicyStatus.</summary>
public enum PolicyStatus : short
{
    Active = 1,
    Expired = 2,
    Cancelled = 3
}
