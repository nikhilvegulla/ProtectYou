using ProtectYou.Core.Enums;

namespace ProtectYou.Core.Entities;

public sealed class ClaimPayment
{
    public Guid PaymentId { get; set; }

    public Guid ClaimId { get; set; }

    public decimal Amount { get; set; }

    public PaymentStatus PaymentStatus { get; set; }

    public DateTime? PaymentDate { get; set; }

    public string? PaymentReference { get; set; }

    /// <summary>UTC. Set by the database when the payment is created.</summary>
    public DateTime CreatedOn { get; set; }
}
