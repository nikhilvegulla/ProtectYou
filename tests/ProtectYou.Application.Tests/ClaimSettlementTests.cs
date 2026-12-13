using ProtectYou.Application.Rules;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class ClaimSettlementTests
{
    [Fact]
    public void SettledAmount_CountsOnlyCompletedPayments()
    {
        ClaimPayment[] payments =
        [
            Payment(300m, PaymentStatus.Completed),
            Payment(200.25m, PaymentStatus.Completed),
            Payment(100m, PaymentStatus.Pending),
            Payment(50m, PaymentStatus.Failed)
        ];

        Assert.Equal(500.25m, ClaimSettlement.CalculateSettledAmount(payments));
    }

    [Fact]
    public void SettledAmount_IsZero_WithoutCompletedPayments()
    {
        Assert.Equal(0m, ClaimSettlement.CalculateSettledAmount([]));
        Assert.Equal(0m, ClaimSettlement.CalculateSettledAmount([Payment(100m, PaymentStatus.Pending)]));
    }

    [Fact]
    public void RemainingAmount_IsApprovedMinusSettled()
    {
        Assert.Equal(499.75m, ClaimSettlement.CalculateRemainingAmount(1_000m, 500.25m));
        Assert.Equal(0m, ClaimSettlement.CalculateRemainingAmount(1_000m, 1_000m));
    }

    [Theory]
    [InlineData(ClaimStatus.Approved, 0.0, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.PartiallyApproved, 0.0, ClaimStatus.PartiallyApproved)]
    [InlineData(ClaimStatus.Approved, 0.01, ClaimStatus.PartiallySettled)]
    [InlineData(ClaimStatus.PartiallyApproved, 999.99, ClaimStatus.PartiallySettled)]
    [InlineData(ClaimStatus.PartiallySettled, 999.99, ClaimStatus.PartiallySettled)]
    [InlineData(ClaimStatus.Approved, 1000.0, ClaimStatus.Settled)]
    [InlineData(ClaimStatus.PartiallyApproved, 1000.0, ClaimStatus.Settled)]
    [InlineData(ClaimStatus.PartiallySettled, 1000.0, ClaimStatus.Settled)]
    public void SettlementStatus_FollowsCompletedPayments(ClaimStatus current, double settled, ClaimStatus expected)
    {
        Assert.Equal(expected, ClaimSettlement.GetSettlementStatus(current, 1_000m, (decimal)settled));
    }

    [Fact]
    public void RemainingAmount_IsNull_WhenNothingIsApproved()
    {
        Assert.Null(ClaimSettlement.CalculateRemainingAmount(null, 0m));
    }

    private static ClaimPayment Payment(decimal amount, PaymentStatus status) =>
        new() { PaymentId = Guid.NewGuid(), Amount = amount, PaymentStatus = status };
}
