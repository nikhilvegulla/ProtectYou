namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.ClaimPaymentIdempotency.</summary>
internal sealed class DbClaimPaymentIdempotency
{
    public Guid ClaimId { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public Guid PaymentId { get; set; }

    public string ResponseJson { get; set; } = string.Empty;

    public DateTime CreatedOn { get; set; }
}
