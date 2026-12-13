using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Models;

namespace ProtectYou.Infrastructure.Tests;

public sealed class DatabaseMappingTests
{
    public DatabaseMappingTests()
    {
        // Fails the whole class if any destination member is unmapped or an enum conversion is missing.
        TestMappers.Configuration.AssertConfigurationIsValid();
    }

    [Fact]
    public void User_RoundTrips_IncludingNullablePhoneAndUserType()
    {
        var user = new User
        {
            UserId = Guid.NewGuid(),
            Name = "Ada Adjuster",
            Email = "ada@example.test",
            PhoneNumber = null,
            UserType = UserType.Adjuster
        };

        DbUser row = TestMappers.Mapper.Map<DbUser>(user);
        User mapped = TestMappers.Mapper.Map<User>(row);

        Assert.Equal((short)UserType.Adjuster, row.UserType);
        Assert.Equal(typeof(short), row.UserType.GetType());
        Assert.Null(row.PhoneNumber);
        Assert.Equal(user.UserId, mapped.UserId);
        Assert.Equal(user.Name, mapped.Name);
        Assert.Equal(user.Email, mapped.Email);
        Assert.Null(mapped.PhoneNumber);
        Assert.Equal(UserType.Adjuster, mapped.UserType);
    }

    [Fact]
    public void Policy_RoundTrips_DatesAmountsAndStatus()
    {
        var policy = new Policy
        {
            PolicyId = Guid.NewGuid(),
            StartDate = new DateOnly(2026, 1, 1),
            UserId = Guid.NewGuid(),
            PolicyNumber = "POL-1",
            PolicyName = "Motor Comprehensive",
            CoverageAmount = 12_345.67m,
            EndDate = new DateOnly(2026, 12, 31),
            CurrencyCode = "GBP",
            PolicyStatus = PolicyStatus.Expired
        };

        DbPolicy row = TestMappers.Mapper.Map<DbPolicy>(policy);
        Policy mapped = TestMappers.Mapper.Map<Policy>(row);

        Assert.Equal((short)PolicyStatus.Expired, row.PolicyStatus);
        Assert.Equal(policy.StartDate, mapped.StartDate);
        Assert.Equal(policy.EndDate, mapped.EndDate);
        Assert.Equal(12_345.67m, mapped.CoverageAmount);
        Assert.Equal("GBP", mapped.CurrencyCode);
        Assert.Equal(PolicyStatus.Expired, mapped.PolicyStatus);
        Assert.Equal(policy.PolicyNumber, mapped.PolicyNumber);
    }

    [Fact]
    public void Claim_RoundTrips_NullableAmountsRowVersionAndStatus()
    {
        byte[] rowVersion = [1, 2, 3, 4, 5, 6, 7, 8];
        var claim = new Claim
        {
            ClaimId = Guid.NewGuid(),
            ClaimNumber = "CLM-1",
            ClaimedBy = Guid.NewGuid(),
            Status = ClaimStatus.PartiallyApproved,
            ClaimedAmount = 2_500.75m,
            PolicyId = Guid.NewGuid(),
            IncidentDate = new DateOnly(2026, 11, 3),
            Description = null,
            CreatedOn = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            AdjusterId = Guid.NewGuid(),
            EstimatedLiability = 2_000m,
            UpdatedOn = null,
            ApprovedAmount = 1_900.50m,
            RepairerEstimateAmount = null,
            RowVersion = rowVersion
        };

        DbClaim row = TestMappers.Mapper.Map<DbClaim>(claim);
        Claim mapped = TestMappers.Mapper.Map<Claim>(row);

        Assert.Equal((short)ClaimStatus.PartiallyApproved, row.Status);
        Assert.Equal(typeof(short), row.Status.GetType());
        Assert.Null(row.Description);
        Assert.Null(row.UpdatedOn);
        Assert.Equal(1_900.50m, row.ApprovedAmount);
        Assert.Null(row.RepairerEstimateAmount);
        Assert.Equal(rowVersion, row.RowVersion);
        Assert.Equal(ClaimStatus.PartiallyApproved, mapped.Status);
        Assert.Equal(claim.ClaimedAmount, mapped.ClaimedAmount);
        Assert.Equal(claim.IncidentDate, mapped.IncidentDate);
        Assert.Null(mapped.Description);
        Assert.Null(mapped.UpdatedOn);
        Assert.Null(mapped.RepairerEstimateAmount);
        Assert.Equal(rowVersion, mapped.RowVersion);
    }

    [Fact]
    public void ClaimListItem_MapsEveryColumn_AndConvertsSmallintStatus()
    {
        var row = new DbClaimListItem
        {
            ClaimId = Guid.NewGuid(),
            ClaimNumber = "CLM-1",
            Status = (short)ClaimStatus.PendingInformation,
            ClaimedAmount = 2_500.75m,
            PolicyId = Guid.NewGuid(),
            IncidentDate = new DateOnly(2026, 11, 3),
            CreatedOn = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc),
            AdjusterId = Guid.NewGuid(),
            ClaimedBy = Guid.NewGuid(),
            EstimatedLiability = 2_000m,
            ApprovedAmount = null,
            AdjusterName = "Priya Raman",
            ClaimantName = "Tom Hughes",
            PolicyNumber = "POL-UK-0001",
            CurrencyCode = "GBP"
        };

        ClaimListItem item = TestMappers.Mapper.Map<ClaimListItem>(row);

        Assert.Equal(ClaimStatus.PendingInformation, item.Status);
        Assert.Equal(row.ClaimId, item.ClaimId);
        Assert.Equal(row.ClaimNumber, item.ClaimNumber);
        Assert.Equal(row.ClaimedAmount, item.ClaimedAmount);
        Assert.Equal(row.PolicyId, item.PolicyId);
        Assert.Equal(row.IncidentDate, item.IncidentDate);
        Assert.Equal(row.CreatedOn, item.CreatedOn);
        Assert.Equal(row.AdjusterId, item.AdjusterId);
        Assert.Equal(row.ClaimedBy, item.ClaimedBy);
        Assert.Equal(row.EstimatedLiability, item.EstimatedLiability);
        Assert.Null(item.ApprovedAmount);
        Assert.Equal(row.AdjusterName, item.AdjusterName);
        Assert.Equal(row.ClaimantName, item.ClaimantName);
        Assert.Equal(row.PolicyNumber, item.PolicyNumber);
        Assert.Equal(row.CurrencyCode, item.CurrencyCode);
    }

    [Fact]
    public void ClaimHistory_RoundTrips_NullableActorAndFieldName()
    {
        var history = new ClaimHistory
        {
            ClaimHistoryId = Guid.NewGuid(),
            ClaimId = Guid.NewGuid(),
            ActionTakenBy = null,
            FieldName = ClaimHistoryField.EstimatedLiability,
            OldValue = null,
            NewValue = "2000.00",
            ActionTakenOn = new DateTime(2026, 12, 2, 9, 30, 0, DateTimeKind.Utc)
        };

        DbClaimHistory row = TestMappers.Mapper.Map<DbClaimHistory>(history);
        ClaimHistory mapped = TestMappers.Mapper.Map<ClaimHistory>(row);

        Assert.Equal((short)ClaimHistoryField.EstimatedLiability, row.FieldName);
        Assert.Null(row.ActionTakenBy);
        Assert.Null(row.OldValue);
        Assert.Null(mapped.ActionTakenBy);
        Assert.Equal(ClaimHistoryField.EstimatedLiability, mapped.FieldName);
        Assert.Equal("2000.00", mapped.NewValue);
        Assert.Equal(history.ActionTakenOn, mapped.ActionTakenOn);
    }

    [Fact]
    public void ClaimPayment_RoundTrips_NullableDateAndReference()
    {
        var payment = new ClaimPayment
        {
            PaymentId = Guid.NewGuid(),
            ClaimId = Guid.NewGuid(),
            Amount = 500.25m,
            PaymentStatus = PaymentStatus.Pending,
            PaymentDate = null,
            PaymentReference = null,
            CreatedOn = new DateTime(2026, 12, 3, 11, 0, 0, DateTimeKind.Utc)
        };

        DbClaimPayment row = TestMappers.Mapper.Map<DbClaimPayment>(payment);
        ClaimPayment mapped = TestMappers.Mapper.Map<ClaimPayment>(row);

        Assert.Equal((short)PaymentStatus.Pending, row.PaymentStatus);
        Assert.Null(row.PaymentDate);
        Assert.Null(row.PaymentReference);
        Assert.Equal(PaymentStatus.Pending, mapped.PaymentStatus);
        Assert.Equal(500.25m, mapped.Amount);
        Assert.Null(mapped.PaymentDate);
        Assert.Null(mapped.PaymentReference);
    }

    [Fact]
    public void Document_RoundTrips_EveryColumn()
    {
        var document = new Document
        {
            DocumentId = Guid.NewGuid(),
            ClaimId = Guid.NewGuid(),
            FileName = "damage photo.jpg",
            StoredFileName = "abc.jpg",
            ContentType = "image/jpeg",
            FileSize = 204_800,
            StoragePath = "claims/documents",
            UploadedBy = Guid.NewGuid(),
            UploadedOn = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc)
        };

        DbDocument row = TestMappers.Mapper.Map<DbDocument>(document);
        Document mapped = TestMappers.Mapper.Map<Document>(row);

        Assert.Equal(document.DocumentId, mapped.DocumentId);
        Assert.Equal(document.ClaimId, mapped.ClaimId);
        Assert.Equal(document.FileName, mapped.FileName);
        Assert.Equal(document.StoredFileName, mapped.StoredFileName);
        Assert.Equal(document.ContentType, mapped.ContentType);
        Assert.Equal(document.FileSize, mapped.FileSize);
        Assert.Equal(document.StoragePath, mapped.StoragePath);
        Assert.Equal(document.UploadedBy, mapped.UploadedBy);
        Assert.Equal(document.UploadedOn, mapped.UploadedOn);
    }

    [Fact]
    public void Mapper_NullRow_IsNotMappedByRepositories()
    {
        Assert.Null(TestMappers.Mapper.Map<User>(null));
        Assert.Null(TestMappers.Mapper.Map<Claim>(null));
    }
}
