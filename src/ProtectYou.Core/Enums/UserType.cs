namespace ProtectYou.Core.Enums;

/// <summary>Stored as SMALLINT in dbo.[User].UserType.</summary>
public enum UserType : short
{
    Claimant = 1,
    Adjuster = 2,
    PartnerRepairer = 3
}
