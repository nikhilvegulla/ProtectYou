using ProtectYou.Application.DTOs;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

/// <summary>Request-shape rules for the assessment, approval and payment endpoints.</summary>
public sealed class FinancialRequestValidatorTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly Guid ActorId = Guid.NewGuid();
    private static readonly byte[] RowVersion = new byte[UpdateClaimStatusRequestValidator.RowVersionLength];

    // Financial assessment

    [Fact]
    public void Assessment_Valid_HasNoErrors_AndAcceptsZeroAndNoRepairerEstimate()
    {
        var validator = new UpdateFinancialAssessmentRequestValidator();

        Assert.Empty(validator.Validate(ClaimId, Assessment(120_000m, 115_000m), ActorId));
        Assert.Empty(validator.Validate(ClaimId, Assessment(0m, 0m), ActorId));
        Assert.Empty(validator.Validate(ClaimId, Assessment(0m, null), ActorId));
    }

    [Theory]
    [InlineData(-0.01, null, "EstimatedLiability", "must not be negative")]
    [InlineData(100.0, -1.0, "RepairerEstimateAmount", "must not be negative")]
    [InlineData(100.001, null, "EstimatedLiability", "at most two decimal places")]
    [InlineData(100.0, 0.005, "RepairerEstimateAmount", "at most two decimal places")]
    public void Assessment_InvalidAmounts_AreRejected(double liability, double? repairer, string field, string message)
    {
        IReadOnlyDictionary<string, string[]> errors = new UpdateFinancialAssessmentRequestValidator().Validate(
            ClaimId, Assessment((decimal)liability, (decimal?)repairer), ActorId);

        Assert.Contains(message, Assert.Single(errors[field]));
    }

    [Fact]
    public void Assessment_MissingLiability_RowVersionAndActor_AreRejected()
    {
        var request = new UpdateFinancialAssessmentRequest();

        IReadOnlyDictionary<string, string[]> errors =
            new UpdateFinancialAssessmentRequestValidator().Validate(Guid.Empty, request, null);

        Assert.Equal(["ActingUserId", "ClaimId", "EstimatedLiability", "RowVersion"], errors.Keys.Order());
    }

    [Fact]
    public void Assessment_AmountAboveTheColumnRange_IsRejected()
    {
        IReadOnlyDictionary<string, string[]> errors = new UpdateFinancialAssessmentRequestValidator().Validate(
            ClaimId, Assessment(10_000_000_000_000_000m, null), ActorId);

        Assert.Contains("must not exceed", Assert.Single(errors["EstimatedLiability"]));
    }

    // Approval

    [Theory]
    [InlineData(0.0, "must be greater than zero")]
    [InlineData(-50.0, "must be greater than zero")]
    [InlineData(10.123, "at most two decimal places")]
    public void Approval_InvalidAmounts_AreRejected(double amount, string message)
    {
        IReadOnlyDictionary<string, string[]> errors =
            new ApproveClaimRequestValidator().Validate(ClaimId, Approval((decimal)amount), ActorId);

        Assert.Contains(message, Assert.Single(errors["ApprovedAmount"]));
    }

    [Fact]
    public void Approval_Valid_HasNoErrors_AndMissingAmountOrLongReason_AreRejected()
    {
        var validator = new ApproveClaimRequestValidator();
        Assert.Empty(validator.Validate(ClaimId, Approval(100_000m), ActorId));

        ApproveClaimRequest request = Approval(100m);
        request.ApprovedAmount = null;
        request.Reason = new string('x', ApproveClaimRequest.ReasonMaxLength + 1);

        Assert.Equal(["ApprovedAmount", "Reason"], validator.Validate(ClaimId, request, ActorId).Keys.Order());
    }

    // Payment

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Completed)]
    [InlineData(PaymentStatus.Failed)]
    public void Payment_EveryPaymentStatus_IsAccepted(PaymentStatus status)
    {
        Assert.Empty(new RecordPaymentRequestValidator().Validate(ClaimId, Payment(20_000m, status), ActorId));
    }

    [Theory]
    [InlineData(0.0, "must be greater than zero")]
    [InlineData(-1.0, "must be greater than zero")]
    [InlineData(0.001, "at most two decimal places")]
    public void Payment_InvalidAmounts_AreRejected(double amount, string message)
    {
        IReadOnlyDictionary<string, string[]> errors = new RecordPaymentRequestValidator().Validate(
            ClaimId, Payment((decimal)amount, PaymentStatus.Completed), ActorId);

        Assert.Contains(message, Assert.Single(errors["Amount"]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData((PaymentStatus)0)]
    [InlineData((PaymentStatus)4)]
    public void Payment_MissingOrUnknownStatus_IsRejected(PaymentStatus? status)
    {
        RecordPaymentRequest request = Payment(10m, PaymentStatus.Completed);
        request.PaymentStatus = status;

        Assert.Contains("PaymentStatus", new RecordPaymentRequestValidator().Validate(ClaimId, request, ActorId).Keys);
    }

    [Fact]
    public void Payment_ReferenceLongerThanTheColumn_IsRejected()
    {
        RecordPaymentRequest request = Payment(10m, PaymentStatus.Completed);
        request.PaymentReference = new string('R', RecordPaymentRequest.PaymentReferenceMaxLength + 1);

        Assert.Contains("PaymentReference", new RecordPaymentRequestValidator().Validate(ClaimId, request, ActorId).Keys);
    }

    [Fact]
    public void Payment_WrongLengthRowVersion_IsRejected()
    {
        RecordPaymentRequest request = Payment(10m, PaymentStatus.Completed);
        request.RowVersion = [1, 2, 3];

        Assert.Contains("RowVersion", new RecordPaymentRequestValidator().Validate(ClaimId, request, ActorId).Keys);
    }

    private static UpdateFinancialAssessmentRequest Assessment(decimal liability, decimal? repairer) => new()
    {
        EstimatedLiability = liability,
        RepairerEstimateAmount = repairer,
        RowVersion = RowVersion
    };

    private static ApproveClaimRequest Approval(decimal amount) => new()
    {
        ApprovedAmount = amount,
        Reason = "Approved based on assessment",
        RowVersion = RowVersion
    };

    [Theory]
    [InlineData(null)]
    [InlineData("3f2b8c1e-7d4a-4f6b-9a51-2c0e8d7b6a90")]
    [InlineData("PAY-retry_01.A~")]
    public void PaymentIdempotencyKey_MissingOrVisibleAscii_IsValid(string? key)
    {
        Assert.Empty(new RecordPaymentRequestValidator().Validate(ClaimId, Payment(10m, PaymentStatus.Completed), ActorId, key));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" key")]
    [InlineData("key ")]
    [InlineData("two words")]
    [InlineData("caf\u00e9")]
    public void PaymentIdempotencyKey_EmptyWhitespaceOrNonAscii_IsRejected(string key)
    {
        IReadOnlyDictionary<string, string[]> errors = new RecordPaymentRequestValidator().Validate(
            ClaimId, Payment(10m, PaymentStatus.Completed), ActorId, key);

        Assert.Equal([RecordPaymentRequestValidator.IdempotencyKeyKey], errors.Keys);
    }

    [Fact]
    public void PaymentIdempotencyKey_LongerThan100Characters_IsRejected()
    {
        var validator = new RecordPaymentRequestValidator();

        Assert.Empty(validator.Validate(ClaimId, Payment(10m, PaymentStatus.Completed), ActorId, new string('k', 100)));
        Assert.Contains(
            RecordPaymentRequestValidator.IdempotencyKeyKey,
            validator.Validate(ClaimId, Payment(10m, PaymentStatus.Completed), ActorId, new string('k', 101)).Keys);
    }

    private static RecordPaymentRequest Payment(decimal amount, PaymentStatus status) => new()
    {
        Amount = amount,
        PaymentStatus = status,
        PaymentReference = "PAY-2026-0004",
        RowVersion = RowVersion
    };
}
