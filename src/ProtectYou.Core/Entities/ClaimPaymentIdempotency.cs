namespace ProtectYou.Core.Entities;

/// <summary>
/// Records that a client's idempotency key created a payment, with the response it received, so a retry
/// of the same request returns that response instead of recording the payment again.
/// </summary>
public sealed class ClaimPaymentIdempotency
{
    public Guid ClaimId { get; set; }

    /// <summary>The client's key, compared exactly (case-sensitive). Unique per claim.</summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>The payment the key created.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>The original successful response, serialised as JSON.</summary>
    public string ResponseJson { get; set; } = string.Empty;

    /// <summary>UTC. Set by the database.</summary>
    public DateTime CreatedOn { get; set; }
}
