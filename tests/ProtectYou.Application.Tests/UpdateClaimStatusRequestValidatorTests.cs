using ProtectYou.Application.DTOs;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class UpdateClaimStatusRequestValidatorTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly Guid ActorId = Guid.NewGuid();

    private readonly UpdateClaimStatusRequestValidator _validator = new();

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        Assert.Empty(_validator.Validate(ClaimId, ValidRequest(), ActorId));
    }

    [Fact]
    public void EmptyClaimId_IsRejected()
    {
        Assert.Contains("ClaimId", _validator.Validate(Guid.Empty, ValidRequest(), ActorId).Keys);
    }

    [Fact]
    public void MissingNewStatus_IsRejected()
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.NewStatus = null;

        Assert.Equal(["NewStatus is required."], _validator.Validate(ClaimId, request, ActorId)["NewStatus"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(-1)]
    public void UndefinedNewStatus_IsRejected(short value)
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.NewStatus = (ClaimStatus)value;

        Assert.Equal(
            [$"'{value}' is not a valid claim status."],
            _validator.Validate(ClaimId, request, ActorId)["NewStatus"]);
    }

    [Theory]
    [InlineData(ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.PendingInformation)]
    [InlineData(ClaimStatus.Rejected)]
    public void ManualWorkflowStatuses_AreAccepted(ClaimStatus status)
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.NewStatus = status;

        Assert.Empty(_validator.Validate(ClaimId, request, ActorId));
    }

    [Theory]
    [InlineData(ClaimStatus.Approved, "/approval")]
    [InlineData(ClaimStatus.PartiallyApproved, "/approval")]
    [InlineData(ClaimStatus.PartiallySettled, "/payments")]
    [InlineData(ClaimStatus.Settled, "/payments")]
    public void FinancialStatuses_AreRejected_AndPointToTheirWorkflow(ClaimStatus status, string workflowRoute)
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.NewStatus = status;

        string message = Assert.Single(_validator.Validate(ClaimId, request, ActorId)["NewStatus"]);
        Assert.Contains(workflowRoute, message);
        Assert.Contains("UnderReview, PendingInformation, Rejected", message);
    }

    [Fact]
    public void Submitted_IsRejected_BecauseItIsOnlyTheInitialStatus()
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.NewStatus = ClaimStatus.Submitted;

        Assert.Contains("NewStatus", _validator.Validate(ClaimId, request, ActorId).Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    public void RowVersionMissingOrWrongLength_IsRejected(int length)
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.RowVersion = new byte[length];

        Assert.Contains("RowVersion", _validator.Validate(ClaimId, request, ActorId).Keys);
    }

    [Fact]
    public void NullRowVersion_IsRejected()
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.RowVersion = null;

        Assert.Equal(["RowVersion is required."], _validator.Validate(ClaimId, request, ActorId)["RowVersion"]);
    }

    [Fact]
    public void Reason_IsLimitedTo500CharactersAfterTrimming()
    {
        UpdateClaimStatusRequest request = ValidRequest();
        request.Reason = "  " + new string('r', 500) + "  ";
        Assert.Empty(_validator.Validate(ClaimId, request, ActorId));

        request.Reason = new string('r', 501);
        Assert.Contains("Reason", _validator.Validate(ClaimId, request, ActorId).Keys);
    }

    [Fact]
    public void MissingOrEmptyActingUser_IsRejected()
    {
        Assert.Contains(
            UpdateClaimStatusRequestValidator.ActingUserIdKey,
            _validator.Validate(ClaimId, ValidRequest(), null).Keys);
        Assert.Contains(
            UpdateClaimStatusRequestValidator.ActingUserIdKey,
            _validator.Validate(ClaimId, ValidRequest(), Guid.Empty).Keys);
    }

    [Fact]
    public void AllErrors_AreReportedTogether()
    {
        var request = new UpdateClaimStatusRequest { NewStatus = null, RowVersion = null, Reason = new string('r', 501) };

        IReadOnlyDictionary<string, string[]> errors = _validator.Validate(Guid.Empty, request, null);

        Assert.Equal(
            ["ActingUserId", "ClaimId", "NewStatus", "Reason", "RowVersion"],
            errors.Keys.Order());
    }

    private static UpdateClaimStatusRequest ValidRequest() => new()
    {
        NewStatus = ClaimStatus.UnderReview,
        Reason = "Starting review",
        RowVersion = new byte[UpdateClaimStatusRequestValidator.RowVersionLength]
    };
}
