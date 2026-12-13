using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Repositories;

namespace ProtectYou.Infrastructure.Tests.Integration;

[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class RepositoryTests : IAsyncLifetime
{
    private readonly SqlServerDatabaseFixture _database;
    private readonly ProtectYouDbContext _dbContext;

    public RepositoryTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _dbContext = database.CreateDbContext();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task UserRepository_MapsAllColumnsAndFiltersByType()
    {
        Guid adjusterId = await _database.InsertUserAsync(UserType.Adjuster);
        var repository = new UserRepository(_dbContext, TestMappers.Mapper);

        User? byId = await repository.GetByIdAsync(adjusterId);

        Assert.NotNull(byId);
        Assert.Equal(adjusterId, byId.UserId);
        Assert.Equal($"{adjusterId:N}@example.test", byId.Email);
        Assert.Null(byId.PhoneNumber);
        Assert.Equal(UserType.Adjuster, byId.UserType);

        User? byEmail = await repository.GetByEmailAsync(byId.Email);
        Assert.Equal(adjusterId, byEmail?.UserId);

        IReadOnlyList<User> adjusters = await repository.GetByUserTypeAsync(UserType.Adjuster);
        Assert.Contains(adjusters, u => u.UserId == adjusterId);
        Assert.All(adjusters, u => Assert.Equal(UserType.Adjuster, u.UserType));

        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
        Assert.Null(await repository.GetByEmailAsync("missing@example.test"));
    }

    [Fact]
    public async Task PolicyRepository_MapsDatesAmountsAndStatus()
    {
        Guid userId = await _database.InsertUserAsync(UserType.Claimant);
        Guid policyId = await _database.InsertPolicyAsync(userId, coverageAmount: 12_345.67m);
        var repository = new PolicyRepository(_dbContext, TestMappers.Mapper);

        Policy? policy = await repository.GetByIdAsync(policyId);

        Assert.NotNull(policy);
        Assert.Equal(userId, policy.UserId);
        Assert.Equal(new DateOnly(2026, 1, 1), policy.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 31), policy.EndDate);
        Assert.Equal(12_345.67m, policy.CoverageAmount);
        Assert.Equal("GBP", policy.CurrencyCode);
        Assert.Equal(PolicyStatus.Active, policy.PolicyStatus);

        Assert.Equal(policyId, (await repository.GetByPolicyNumberAsync(policy.PolicyNumber))?.PolicyId);
        Assert.Equal(policyId, Assert.Single(await repository.GetByUserIdAsync(userId)).PolicyId);

        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
        Assert.Null(await repository.GetByPolicyNumberAsync("POL-MISSING"));
        Assert.Empty(await repository.GetByUserIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ClaimRepository_CreateThenRead_RoundTripsEveryColumn()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        var repository = new ClaimRepository(_dbContext, TestMappers.Mapper);
        Claim claim = parties.NewClaim();
        DateTime beforeInsert = DateTime.UtcNow.AddSeconds(-5);

        await repository.CreateAsync(claim);

        Assert.NotEqual(Guid.Empty, claim.ClaimId);
        Assert.InRange(claim.CreatedOn, beforeInsert, DateTime.UtcNow.AddSeconds(5));
        Assert.Equal(8, claim.RowVersion.Length);

        Claim? stored = await repository.GetByIdAsync(claim.ClaimId);

        Assert.NotNull(stored);
        Assert.Equal(claim.ClaimNumber, stored.ClaimNumber);
        Assert.Equal(parties.ClaimantId, stored.ClaimedBy);
        Assert.Equal(ClaimStatus.Submitted, stored.Status);
        Assert.Equal(2_500.75m, stored.ClaimedAmount);
        Assert.Equal(parties.PolicyId, stored.PolicyId);
        Assert.Equal(new DateOnly(2026, 11, 3), stored.IncidentDate);
        Assert.Equal(claim.Description, stored.Description);
        Assert.Equal(claim.CreatedOn, stored.CreatedOn);
        Assert.Equal(parties.AdjusterId, stored.AdjusterId);
        Assert.Equal(2_000m, stored.EstimatedLiability);
        Assert.Null(stored.UpdatedOn);
        Assert.Null(stored.ApprovedAmount);
        Assert.Equal(1_850.40m, stored.RepairerEstimateAmount);
        Assert.Equal(claim.RowVersion, stored.RowVersion);

        IReadOnlyList<short> rawStatus = await _database.QueryAsync<short>(
            "SELECT Status FROM dbo.Claim WHERE ClaimId = @ClaimId;", new { claim.ClaimId });
        Assert.Equal((short)ClaimStatus.Submitted, Assert.Single(rawStatus));
    }

    [Fact]
    public async Task ClaimRepository_Lookups_FindByNumberAdjusterAndStatus()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        var repository = new ClaimRepository(_dbContext, TestMappers.Mapper);
        Claim older = parties.NewClaim();
        Claim newer = parties.NewClaim();
        await repository.CreateAsync(older);
        await repository.CreateAsync(newer);

        Assert.Equal(older.ClaimId, (await repository.GetByClaimNumberAsync(older.ClaimNumber))?.ClaimId);

        IReadOnlyList<Claim> adjusterClaims = await repository.GetClaimsByAdjusterAsync(parties.AdjusterId);
        Assert.Equal(
            new[] { older.ClaimId, newer.ClaimId }.Order(),
            adjusterClaims.Select(c => c.ClaimId).Order());
        Assert.True(adjusterClaims[0].CreatedOn >= adjusterClaims[1].CreatedOn);

        IReadOnlyList<Claim> submitted = await repository.GetClaimsByStatusAsync(ClaimStatus.Submitted);
        Assert.Contains(submitted, c => c.ClaimId == older.ClaimId);
        Assert.All(submitted, c => Assert.Equal(ClaimStatus.Submitted, c.Status));
        Assert.DoesNotContain(
            await repository.GetClaimsByStatusAsync(ClaimStatus.Settled),
            c => c.ClaimId == older.ClaimId);

        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
        Assert.Null(await repository.GetByClaimNumberAsync("CLM-MISSING"));
        Assert.Empty(await repository.GetClaimsByAdjusterAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ClaimRepository_Update_PersistsMutableFieldsAndRefreshesRowVersion()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        var repository = new ClaimRepository(_dbContext, TestMappers.Mapper);
        Claim claim = parties.NewClaim();
        await repository.CreateAsync(claim);
        byte[] originalRowVersion = claim.RowVersion;

        claim.Status = ClaimStatus.PartiallyApproved;
        claim.EstimatedLiability = 2_100m;
        claim.ApprovedAmount = 1_900.50m;
        claim.RepairerEstimateAmount = null;
        claim.Description = null;
        claim.ClaimedAmount = 999_999m;

        Assert.True(await repository.UpdateAsync(claim));

        Assert.NotNull(claim.UpdatedOn);
        Assert.NotEqual(originalRowVersion, claim.RowVersion);

        Claim stored = (await repository.GetByIdAsync(claim.ClaimId))!;
        Assert.Equal(ClaimStatus.PartiallyApproved, stored.Status);
        Assert.Equal(2_100m, stored.EstimatedLiability);
        Assert.Equal(1_900.50m, stored.ApprovedAmount);
        Assert.Null(stored.RepairerEstimateAmount);
        Assert.Null(stored.Description);
        Assert.Equal(2_500.75m, stored.ClaimedAmount);
        Assert.Equal(claim.UpdatedOn, stored.UpdatedOn);
        Assert.Equal(claim.RowVersion, stored.RowVersion);
    }

    [Fact]
    public async Task ClaimRepository_Update_WithStaleRowVersionOrMissingClaim_ReturnsFalse()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        var repository = new ClaimRepository(_dbContext, TestMappers.Mapper);
        Claim claim = parties.NewClaim();
        await repository.CreateAsync(claim);

        Claim staleCopy = (await repository.GetByIdAsync(claim.ClaimId))!;
        claim.Status = ClaimStatus.UnderReview;
        Assert.True(await repository.UpdateAsync(claim));

        staleCopy.Status = ClaimStatus.Rejected;
        Assert.False(await repository.UpdateAsync(staleCopy));
        Assert.Equal(ClaimStatus.UnderReview, (await repository.GetByIdAsync(claim.ClaimId))!.Status);

        Claim missing = parties.NewClaim();
        missing.ClaimId = Guid.NewGuid();
        missing.RowVersion = claim.RowVersion;
        Assert.False(await repository.UpdateAsync(missing));
    }

    [Fact]
    public async Task ClaimHistoryRepository_CreatesAndReadsInOrder()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        Claim claim = parties.NewClaim();
        await new ClaimRepository(_dbContext, TestMappers.Mapper).CreateAsync(claim);
        var repository = new ClaimHistoryRepository(_dbContext, TestMappers.Mapper);

        ClaimHistory first = parties.NewStatusHistory(claim.ClaimId, ClaimStatus.Submitted, ClaimStatus.UnderReview);
        first.Reason = "Initial review started";
        ClaimHistory second = new()
        {
            ClaimId = claim.ClaimId,
            ActionTakenBy = null,
            FieldName = ClaimHistoryField.EstimatedLiability,
            OldValue = null,
            NewValue = "2000.00"
        };

        await repository.CreateAsync(first);
        await repository.CreateAsync(second);

        Assert.NotEqual(Guid.Empty, first.ClaimHistoryId);
        Assert.NotEqual(default, first.ActionTakenOn);

        IReadOnlyList<ClaimHistory> history = await repository.GetByClaimIdAsync(claim.ClaimId);

        Assert.Equal(2, history.Count);
        Assert.Contains(history, h =>
            h.ClaimHistoryId == first.ClaimHistoryId
            && h.FieldName == ClaimHistoryField.Status
            && h.ActionTakenBy == parties.AdjusterId
            && h.OldValue == "Submitted"
            && h.NewValue == "UnderReview"
            && h.Reason == "Initial review started"
            && h.ActionTakenOn == first.ActionTakenOn);
        Assert.Contains(history, h =>
            h.ClaimHistoryId == second.ClaimHistoryId
            && h.FieldName == ClaimHistoryField.EstimatedLiability
            && h.ActionTakenBy is null
            && h.OldValue is null
            && h.Reason is null);
        Assert.True(history[0].ActionTakenOn <= history[1].ActionTakenOn);

        Assert.Empty(await repository.GetByClaimIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ClaimPaymentRepository_CompletedAmountCountsOnlyCompletedPayments()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        Claim claim = parties.NewClaim();
        await new ClaimRepository(_dbContext, TestMappers.Mapper).CreateAsync(claim);
        var repository = new ClaimPaymentRepository(_dbContext, TestMappers.Mapper);

        Assert.Equal(0m, await repository.GetCompletedAmountByClaimIdAsync(claim.ClaimId));

        var completed = new ClaimPayment
        {
            ClaimId = claim.ClaimId,
            Amount = 500.25m,
            PaymentStatus = PaymentStatus.Completed,
            PaymentDate = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc),
            PaymentReference = "PAY-001"
        };
        var pending = new ClaimPayment { ClaimId = claim.ClaimId, Amount = 300m, PaymentStatus = PaymentStatus.Pending };
        var failed = new ClaimPayment { ClaimId = claim.ClaimId, Amount = 200m, PaymentStatus = PaymentStatus.Failed };

        await repository.CreateAsync(completed);
        await repository.CreateAsync(pending);
        await repository.CreateAsync(failed);

        Assert.NotEqual(default, completed.CreatedOn);
        Assert.Equal(500.25m, await repository.GetCompletedAmountByClaimIdAsync(claim.ClaimId));

        ClaimPayment? stored = await repository.GetByIdAsync(completed.PaymentId);
        Assert.NotNull(stored);
        Assert.Equal(PaymentStatus.Completed, stored.PaymentStatus);
        Assert.Equal(500.25m, stored.Amount);
        Assert.Equal(completed.PaymentDate, stored.PaymentDate);
        Assert.Equal("PAY-001", stored.PaymentReference);
        Assert.Equal(completed.CreatedOn, stored.CreatedOn);

        Assert.Equal(3, (await repository.GetByClaimIdAsync(claim.ClaimId)).Count);

        pending.PaymentStatus = PaymentStatus.Completed;
        pending.PaymentDate = new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc);
        pending.PaymentReference = "PAY-002";
        Assert.True(await repository.UpdateStatusAsync(pending, PaymentStatus.Pending));
        // Compare-and-set: the stored status is no longer Pending, so a second update changes nothing.
        Assert.False(await repository.UpdateStatusAsync(pending, PaymentStatus.Pending));

        Assert.Equal(800.25m, await repository.GetCompletedAmountByClaimIdAsync(claim.ClaimId));
        Assert.Equal("PAY-002", (await repository.GetByIdAsync(pending.PaymentId))?.PaymentReference);

        Assert.False(await repository.UpdateStatusAsync(new ClaimPayment { PaymentId = Guid.NewGuid() }, PaymentStatus.Pending));
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
        Assert.Equal(0m, await repository.GetCompletedAmountByClaimIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task DocumentRepository_CreatesAndReads()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        Claim claim = parties.NewClaim();
        await new ClaimRepository(_dbContext, TestMappers.Mapper).CreateAsync(claim);
        var repository = new DocumentRepository(_dbContext, TestMappers.Mapper);
        Document document = parties.NewDocument(claim.ClaimId);

        await repository.CreateAsync(document);

        Assert.NotEqual(Guid.Empty, document.DocumentId);
        Assert.NotEqual(default, document.UploadedOn);

        Document? stored = await repository.GetByIdAsync(document.DocumentId);
        Assert.NotNull(stored);
        Assert.Equal(claim.ClaimId, stored.ClaimId);
        Assert.Equal("damage photo.jpg", stored.FileName);
        Assert.Equal(document.StoredFileName, stored.StoredFileName);
        Assert.Equal("image/jpeg", stored.ContentType);
        Assert.Equal(204_800L, stored.FileSize);
        Assert.Equal("claims/documents", stored.StoragePath);
        Assert.Equal(parties.AdjusterId, stored.UploadedBy);
        Assert.Equal(document.UploadedOn, stored.UploadedOn);

        Assert.Equal(document.DocumentId, Assert.Single(await repository.GetByClaimIdAsync(claim.ClaimId)).DocumentId);

        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
        Assert.Empty(await repository.GetByClaimIdAsync(Guid.NewGuid()));
    }
}
