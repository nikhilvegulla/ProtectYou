using ProtectYou.Application.Rules;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class ClaimFinancialRulesTests
{
    [Theory]
    [InlineData(ClaimStatus.Submitted, false)]
    [InlineData(ClaimStatus.UnderReview, true)]
    [InlineData(ClaimStatus.PendingInformation, true)]
    [InlineData(ClaimStatus.Approved, false)]
    [InlineData(ClaimStatus.PartiallyApproved, false)]
    [InlineData(ClaimStatus.Rejected, false)]
    [InlineData(ClaimStatus.PartiallySettled, false)]
    [InlineData(ClaimStatus.Settled, false)]
    public void Assessment_IsAllowedOnlyInTheReviewStates(ClaimStatus status, bool allowed)
    {
        Assert.Equal(allowed, ClaimFinancialRules.CanAssess(status));
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted, false)]
    [InlineData(ClaimStatus.UnderReview, true)]
    [InlineData(ClaimStatus.PendingInformation, false)]
    [InlineData(ClaimStatus.Approved, false)]
    [InlineData(ClaimStatus.PartiallyApproved, false)]
    [InlineData(ClaimStatus.Rejected, false)]
    [InlineData(ClaimStatus.PartiallySettled, false)]
    [InlineData(ClaimStatus.Settled, false)]
    public void Approval_FollowsTheLifecycle_OnlyFromUnderReview(ClaimStatus status, bool allowed)
    {
        Assert.Equal(allowed, ClaimFinancialRules.CanApprove(status));
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted, false)]
    [InlineData(ClaimStatus.UnderReview, false)]
    [InlineData(ClaimStatus.PendingInformation, false)]
    [InlineData(ClaimStatus.Approved, true)]
    [InlineData(ClaimStatus.PartiallyApproved, true)]
    [InlineData(ClaimStatus.Rejected, false)]
    [InlineData(ClaimStatus.PartiallySettled, true)]
    [InlineData(ClaimStatus.Settled, false)]
    public void Payments_AreAcceptedOnlyAfterApproval_AndBeforeSettlement(ClaimStatus status, bool allowed)
    {
        Assert.Equal(allowed, ClaimFinancialRules.CanReceivePayments(status));
    }

    [Fact]
    public void ApprovalStatus_IsApproved_ForTheFullLiability_AndPartiallyApproved_BelowIt()
    {
        Assert.Equal(ClaimStatus.Approved, ClaimFinancialRules.GetApprovalStatus(120_000m, 120_000.00m));
        Assert.Equal(ClaimStatus.PartiallyApproved, ClaimFinancialRules.GetApprovalStatus(100_000m, 120_000m));
        Assert.Equal(ClaimStatus.PartiallyApproved, ClaimFinancialRules.GetApprovalStatus(119_999.99m, 120_000m));
    }
}
