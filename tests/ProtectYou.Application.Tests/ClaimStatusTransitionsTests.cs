using ProtectYou.Application.Rules;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class ClaimStatusTransitionsTests
{
    [Fact]
    public void ManuallySettableStatuses_AreOnlyTheReviewWorkflowStatuses()
    {
        Assert.Equal(
            [ClaimStatus.UnderReview, ClaimStatus.PendingInformation, ClaimStatus.Rejected],
            ClaimStatusTransitions.ManuallySettableStatuses);

        foreach (ClaimStatus status in Enum.GetValues<ClaimStatus>())
        {
            bool expected = status is ClaimStatus.UnderReview or ClaimStatus.PendingInformation or ClaimStatus.Rejected;
            Assert.Equal(expected, ClaimStatusTransitions.IsManuallySettable(status));
        }
    }

    [Fact]
    public void ManualTransitions_AreExactlyTheFourReviewWorkflowMoves()
    {
        string[] manual = Enum.GetValues<ClaimStatus>()
            .SelectMany(from => ClaimStatusTransitions.GetAllowedNextStatuses(from)
                .Where(ClaimStatusTransitions.IsManuallySettable)
                .Select(to => $"{from}->{to}"))
            .Order()
            .ToArray();

        Assert.Equal(
            [
                "PendingInformation->UnderReview",
                "Submitted->UnderReview",
                "UnderReview->PendingInformation",
                "UnderReview->Rejected"
            ],
            manual);
    }

    /// <summary>The lifecycle from the engineering standards, written out independently of the implementation.</summary>
    public static TheoryData<ClaimStatus, ClaimStatus> AllowedTransitions => new()
    {
        { ClaimStatus.Submitted, ClaimStatus.UnderReview },
        { ClaimStatus.UnderReview, ClaimStatus.PendingInformation },
        { ClaimStatus.UnderReview, ClaimStatus.Approved },
        { ClaimStatus.UnderReview, ClaimStatus.PartiallyApproved },
        { ClaimStatus.UnderReview, ClaimStatus.Rejected },
        { ClaimStatus.PendingInformation, ClaimStatus.UnderReview },
        { ClaimStatus.Approved, ClaimStatus.PartiallySettled },
        { ClaimStatus.Approved, ClaimStatus.Settled },
        { ClaimStatus.PartiallyApproved, ClaimStatus.PartiallySettled },
        { ClaimStatus.PartiallyApproved, ClaimStatus.Settled },
        { ClaimStatus.PartiallySettled, ClaimStatus.Settled }
    };

    /// <summary>Every other ordered pair of statuses, including "to the same status".</summary>
    public static TheoryData<ClaimStatus, ClaimStatus> DisallowedTransitions
    {
        get
        {
            var allowed = AllowedTransitions.Select(row => ((ClaimStatus)row[0], (ClaimStatus)row[1])).ToHashSet();
            var data = new TheoryData<ClaimStatus, ClaimStatus>();

            foreach (ClaimStatus from in Enum.GetValues<ClaimStatus>())
            {
                foreach (ClaimStatus to in Enum.GetValues<ClaimStatus>())
                {
                    if (!allowed.Contains((from, to)))
                    {
                        data.Add(from, to);
                    }
                }
            }

            return data;
        }
    }

    [Fact]
    public void TheTestDataCoversEveryPairExactlyOnce()
    {
        Assert.Equal(11, AllowedTransitions.Count());
        Assert.Equal(64 - 11, DisallowedTransitions.Count());
    }

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void IsAllowed_ReturnsTrue_ForEveryLifecycleTransition(ClaimStatus from, ClaimStatus to)
    {
        Assert.True(ClaimStatusTransitions.IsAllowed(from, to));
        Assert.Contains(to, ClaimStatusTransitions.GetAllowedNextStatuses(from));
    }

    [Theory]
    [MemberData(nameof(DisallowedTransitions))]
    public void IsAllowed_ReturnsFalse_ForEveryOtherPair(ClaimStatus from, ClaimStatus to)
    {
        Assert.False(ClaimStatusTransitions.IsAllowed(from, to));
        Assert.DoesNotContain(to, ClaimStatusTransitions.GetAllowedNextStatuses(from));
    }

    [Theory]
    [InlineData(ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Settled)]
    public void TerminalStatuses_AllowNoTransitions(ClaimStatus status)
    {
        Assert.True(ClaimStatusTransitions.IsTerminal(status));
        Assert.Empty(ClaimStatusTransitions.GetAllowedNextStatuses(status));
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted)]
    [InlineData(ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.PendingInformation)]
    [InlineData(ClaimStatus.Approved)]
    [InlineData(ClaimStatus.PartiallyApproved)]
    [InlineData(ClaimStatus.PartiallySettled)]
    public void NonTerminalStatuses_AreNotTerminal(ClaimStatus status)
    {
        Assert.False(ClaimStatusTransitions.IsTerminal(status));
    }

    [Fact]
    public void UndefinedStatus_HasNoAllowedTransitions()
    {
        Assert.Empty(ClaimStatusTransitions.GetAllowedNextStatuses((ClaimStatus)99));
        Assert.False(ClaimStatusTransitions.IsAllowed((ClaimStatus)99, ClaimStatus.UnderReview));
    }
}
