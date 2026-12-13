namespace ProtectYou.Application.DTOs;

/// <summary>Codes carried by <see cref="ServiceError.Code"/>. Clients may rely on them, so do not rename them.</summary>
public static class ServiceErrorCodes
{
    public const string ClaimNotFound = "ClaimNotFound";

    /// <summary>The transition is not in the claim lifecycle, or the current status is terminal.</summary>
    public const string InvalidStatusTransition = "InvalidStatusTransition";

    /// <summary>The claim was changed by someone else since the client read it.</summary>
    public const string ConcurrencyConflict = "ConcurrencyConflict";

    /// <summary>The claim's status does not allow a financial assessment, or the new liability is below the approved amount.</summary>
    public const string AssessmentNotAllowed = "AssessmentNotAllowed";

    /// <summary>Approval needs an estimated liability above zero first.</summary>
    public const string FinancialAssessmentRequired = "FinancialAssessmentRequired";

    /// <summary>The approved amount exceeds the estimated liability or the claimed amount.</summary>
    public const string ApprovalAmountExceedsLimit = "ApprovalAmountExceedsLimit";

    /// <summary>The claim's status does not accept payments (not approved yet, rejected or already settled).</summary>
    public const string PaymentNotAllowed = "PaymentNotAllowed";

    /// <summary>The completed payment would take completed payments above the approved amount.</summary>
    public const string PaymentLimitExceeded = "PaymentLimitExceeded";

    /// <summary>The idempotency key was already used for this claim with a different payment request.</summary>
    public const string IdempotencyKeyReused = "IdempotencyKeyReused";

    /// <summary>The payment does not exist or belongs to another claim.</summary>
    public const string PaymentNotFound = "PaymentNotFound";

    /// <summary>The payment is already Completed or Failed; those statuses are final.</summary>
    public const string InvalidPaymentStatusTransition = "InvalidPaymentStatusTransition";

    /// <summary>The document does not exist or belongs to another claim.</summary>
    public const string DocumentNotFound = "DocumentNotFound";

    /// <summary>The document's metadata exists but its file is not in storage.</summary>
    public const string DocumentFileMissing = "DocumentFileMissing";
}
