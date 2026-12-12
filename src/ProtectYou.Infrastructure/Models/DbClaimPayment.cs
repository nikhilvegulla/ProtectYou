namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.ClaimPayment. PaymentStatus is the SMALLINT value, not the enum name.</summary>
internal sealed class DbClaimPayment
{
    public Guid PaymentId { get; set; }

    public Guid ClaimId { get; set; }

    public decimal Amount { get; set; }

    public short PaymentStatus { get; set; }

    public DateTime? PaymentDate { get; set; }

    public string? PaymentReference { get; set; }

    public DateTime CreatedOn { get; set; }
}
