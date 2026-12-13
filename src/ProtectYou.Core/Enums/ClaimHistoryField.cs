namespace ProtectYou.Core.Enums;

/// <summary>The claim field a history entry records. Stored as SMALLINT in dbo.ClaimHistory.FieldName.</summary>
public enum ClaimHistoryField : short
{
    Status = 1,
    AdjusterId = 2,
    EstimatedLiability = 3,
    ApprovedAmount = 4,
    RepairerEstimateAmount = 5,
    Description = 6,

    /// <summary>A payment's status (Pending to Completed or Failed); the payment is named in the entry's reason.</summary>
    PaymentStatus = 7
}
