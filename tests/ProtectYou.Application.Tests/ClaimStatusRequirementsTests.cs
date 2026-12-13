using ProtectYou.Application.Rules;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class ClaimStatusRequirementsTests
{
    private const decimal Liability = 1_000m;

    [Theory]
    [InlineData(1_000d, true)]
    [InlineData(999.99, false)]
    [InlineData(0d, false)]
    [InlineData(null, false)]
    public void Approved_RequiresApprovedAmountEqualToEstimatedLiability(double? approved, bool met)
    {
        Assert.Equal(met, ClaimStatusRequirements.GetUnmetRequirement(Claim(approved), ClaimStatus.Approved, 0m) is null);
    }

    [Theory]
    [InlineData(600d, true)]
    [InlineData(0.01, true)]
    [InlineData(1_000d, false)]
    [InlineData(0d, false)]
    [InlineData(null, false)]
    public void PartiallyApproved_RequiresApprovedAmountAboveZeroAndBelowEstimatedLiability(double? approved, bool met)
    {
        Assert.Equal(met, ClaimStatusRequirements.GetUnmetRequirement(Claim(approved), ClaimStatus.PartiallyApproved, 0m) is null);
    }

    [Theory]
    [InlineData(400d, true)]
    [InlineData(0.01, true)]
    [InlineData(0d, false)]
    [InlineData(1_000d, false)]
    public void PartiallySettled_RequiresSettledAmountAboveZeroAndBelowApprovedAmount(double settled, bool met)
    {
        Assert.Equal(
            met,
            ClaimStatusRequirements.GetUnmetRequirement(Claim(1_000), ClaimStatus.PartiallySettled, (decimal)settled) is null);
    }

    [Theory]
    [InlineData(1_000d, true)]
    [InlineData(999.99, false)]
    [InlineData(0d, false)]
    public void Settled_RequiresSettledAmountEqualToApprovedAmount(double settled, bool met)
    {
        Assert.Equal(
            met,
            ClaimStatusRequirements.GetUnmetRequirement(Claim(1_000), ClaimStatus.Settled, (decimal)settled) is null);
    }

    [Theory]
    [InlineData(ClaimStatus.PartiallySettled)]
    [InlineData(ClaimStatus.Settled)]
    public void SettlementStatuses_RequireAnApprovedAmount(ClaimStatus status)
    {
        Assert.NotNull(ClaimStatusRequirements.GetUnmetRequirement(Claim(null), status, 0m));
    }

    [Theory]
    [InlineData(ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.PendingInformation)]
    [InlineData(ClaimStatus.Rejected)]
    public void OtherStatuses_HaveNoAmountRequirements(ClaimStatus status)
    {
        Assert.Null(ClaimStatusRequirements.GetUnmetRequirement(Claim(null), status, 0m));
    }

    [Fact]
    public void UnmetRequirement_NamesTheAmountsInInvariantFormat()
    {
        string? message = ClaimStatusRequirements.GetUnmetRequirement(Claim(1_000), ClaimStatus.Settled, 1_234.5m);

        Assert.Equal(
            "A claim can be Settled only when completed payments (1234.50) equal the approved amount (1000.00).",
            message);
    }

    private static Claim Claim(double? approvedAmount) => new()
    {
        EstimatedLiability = Liability,
        ApprovedAmount = (decimal?)approvedAmount
    };
}
