using ProtectYou.Application.DTOs;
using ProtectYou.Application.Rules;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class PaymentStatusTransitionsTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly Guid PaymentId = Guid.NewGuid();
    private static readonly Guid ActorId = Guid.NewGuid();

    public static TheoryData<PaymentStatus, PaymentStatus, bool> EveryPair()
    {
        var data = new TheoryData<PaymentStatus, PaymentStatus, bool>();

        foreach (PaymentStatus from in Enum.GetValues<PaymentStatus>())
        {
            foreach (PaymentStatus to in Enum.GetValues<PaymentStatus>())
            {
                data.Add(from, to, from == PaymentStatus.Pending && to is PaymentStatus.Completed or PaymentStatus.Failed);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryPair))]
    public void OnlyPendingToCompletedOrFailed_IsAllowed(PaymentStatus from, PaymentStatus to, bool allowed)
    {
        Assert.Equal(allowed, PaymentStatusTransitions.IsAllowed(from, to));
    }

    [Fact]
    public void CompletedAndFailed_AreTerminal()
    {
        Assert.False(PaymentStatusTransitions.IsTerminal(PaymentStatus.Pending));
        Assert.True(PaymentStatusTransitions.IsTerminal(PaymentStatus.Completed));
        Assert.True(PaymentStatusTransitions.IsTerminal(PaymentStatus.Failed));
    }

    [Theory]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    public void Validator_AcceptsCompletedAndFailed(PaymentStatus status)
    {
        Assert.Empty(new UpdatePaymentStatusRequestValidator().Validate(ClaimId, PaymentId, Request(status), ActorId));
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData((PaymentStatus)0)]
    [InlineData((PaymentStatus)9)]
    public void Validator_RejectsPendingAndUndefinedStatuses(PaymentStatus status)
    {
        Assert.Equal(
            ["PaymentStatus"],
            new UpdatePaymentStatusRequestValidator().Validate(ClaimId, PaymentId, Request(status), ActorId).Keys);
    }

    [Fact]
    public void Validator_ReportsEveryInvalidField()
    {
        var request = new UpdatePaymentStatusRequest
        {
            PaymentReference = new string('r', RecordPaymentRequest.PaymentReferenceMaxLength + 1),
            Reason = new string('x', UpdatePaymentStatusRequest.ReasonMaxLength + 1),
            RowVersion = [1, 2]
        };

        IReadOnlyDictionary<string, string[]> errors =
            new UpdatePaymentStatusRequestValidator().Validate(Guid.Empty, Guid.Empty, request, null);

        Assert.Equal(
            ["ActingUserId", "ClaimId", "PaymentId", "PaymentReference", "PaymentStatus", "Reason", "RowVersion"],
            errors.Keys.Order());
    }

    private static UpdatePaymentStatusRequest Request(PaymentStatus status) => new()
    {
        PaymentStatus = status,
        RowVersion = new byte[UpdateClaimStatusRequestValidator.RowVersionLength]
    };
}
