using ProtectYou.Application.DTOs;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Repositories;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>
/// <see cref="ClaimRepository.SearchAsync"/> against real SQL Server. The database is shared by the
/// whole test run, so every test filters by its own new adjuster or a unique claim-number prefix.
/// </summary>
[Collection(SqlServerDatabaseFixture.CollectionName)]
[Trait("Category", "Integration")]
public sealed class ClaimSearchTests : IAsyncLifetime
{
    private static readonly DateTime BaseCreatedOn = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private readonly SqlServerDatabaseFixture _database;
    private readonly ProtectYouDbContext _dbContext;
    private readonly ClaimRepository _repository;

    public ClaimSearchTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _dbContext = database.CreateDbContext();
        _repository = new ClaimRepository(_dbContext, TestMappers.Mapper);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _dbContext.DisposeAsync();

    [Fact]
    public async Task Search_ByAdjuster_ReturnsOnlyThatAdjustersClaims_WithEveryListColumn()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        ClaimParties otherParties = await ClaimParties.CreateAsync(_database);
        Claim claim = await InsertClaimAsync(parties, BaseCreatedOn, c => c.ApprovedAmount = 1_500m);
        await InsertClaimAsync(otherParties, BaseCreatedOn);

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(Criteria(parties));

        ClaimListItem item = Assert.Single(page.Items);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(1, page.TotalPages);
        Assert.Equal(claim.ClaimId, item.ClaimId);
        Assert.Equal(claim.ClaimNumber, item.ClaimNumber);
        Assert.Equal(ClaimStatus.Submitted, item.Status);
        Assert.Equal(claim.ClaimedAmount, item.ClaimedAmount);
        Assert.Equal(claim.PolicyId, item.PolicyId);
        Assert.Equal(claim.IncidentDate, item.IncidentDate);
        Assert.Equal(BaseCreatedOn, item.CreatedOn);
        Assert.Equal(parties.AdjusterId, item.AdjusterId);
        Assert.Equal(parties.ClaimantId, item.ClaimedBy);
        Assert.Equal(claim.EstimatedLiability, item.EstimatedLiability);
        Assert.Equal(1_500m, item.ApprovedAmount);

        // Display columns joined from User and Policy (values set by the fixture's insert helpers).
        Assert.Equal($"{UserType.Adjuster} {parties.AdjusterId:N}", item.AdjusterName);
        Assert.Equal($"{UserType.Claimant} {parties.ClaimantId:N}", item.ClaimantName);
        Assert.Equal($"POL-{parties.PolicyId:N}", item.PolicyNumber);
        Assert.Equal("GBP", item.CurrencyCode);
    }

    [Fact]
    public async Task Search_ByStatus_ReturnsOnlyMatchingStatus()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        Claim underReview = await InsertClaimAsync(parties, BaseCreatedOn, c => c.Status = ClaimStatus.UnderReview);
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.Status = ClaimStatus.Submitted);

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(
            Criteria(parties, status: ClaimStatus.UnderReview));

        Assert.Equal(underReview.ClaimId, Assert.Single(page.Items).ClaimId);
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task Search_ByIncidentDateRange_IsInclusiveOnBothEnds()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        await InsertClaimAsync(parties, BaseCreatedOn, c => c.IncidentDate = new DateOnly(2026, 3, 31));
        Claim onFrom = await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.IncidentDate = new DateOnly(2026, 4, 1));
        Claim onTo = await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(2), c => c.IncidentDate = new DateOnly(2026, 4, 30));
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(3), c => c.IncidentDate = new DateOnly(2026, 5, 1));

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(
            Criteria(parties, from: new DateOnly(2026, 4, 1), to: new DateOnly(2026, 4, 30)));

        Assert.Equal([onTo.ClaimId, onFrom.ClaimId], page.Items.Select(i => i.ClaimId));
        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public async Task Search_WithOnlyFromOrOnlyTo_AppliesThatBound()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        Claim early = await InsertClaimAsync(parties, BaseCreatedOn, c => c.IncidentDate = new DateOnly(2026, 1, 10));
        Claim late = await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.IncidentDate = new DateOnly(2026, 9, 10));

        PagedResult<ClaimListItem> fromOnly = await _repository.SearchAsync(Criteria(parties, from: new DateOnly(2026, 6, 1)));
        PagedResult<ClaimListItem> toOnly = await _repository.SearchAsync(Criteria(parties, to: new DateOnly(2026, 6, 1)));

        Assert.Equal(late.ClaimId, Assert.Single(fromOnly.Items).ClaimId);
        Assert.Equal(early.ClaimId, Assert.Single(toOnly.Items).ClaimId);
    }

    [Fact]
    public async Task Search_ByClaimNumber_MatchesAnywhereInTheNumber()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        string prefix = UniquePrefix();
        Claim match = await InsertClaimAsync(parties, BaseCreatedOn, c => c.ClaimNumber = $"{prefix}-ALPHA-01");
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.ClaimNumber = $"{prefix}-BETA-02");

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(Criteria(claimNumber: $"{prefix}-ALPHA"));
        PagedResult<ClaimListItem> middle = await _repository.SearchAsync(Criteria(parties, claimNumber: "LPHA-0"));

        Assert.Equal(match.ClaimId, Assert.Single(page.Items).ClaimId);
        Assert.Equal(match.ClaimId, Assert.Single(middle.Items).ClaimId);
    }

    [Theory]
    [InlineData("A%B", "AXB")]
    [InlineData("C_D", "CXD")]
    [InlineData("E[F]G", "EFG")]
    [InlineData(@"H\I", "HI")]
    public async Task Search_ByClaimNumber_TreatsLikeSpecialCharactersLiterally(string literal, string wildcardMatch)
    {
        // Without escaping, each search would also match (or only match) the wildcard look-alike.
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        string prefix = UniquePrefix();
        Claim literalClaim = await InsertClaimAsync(parties, BaseCreatedOn, c => c.ClaimNumber = $"{prefix}-{literal}");
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.ClaimNumber = $"{prefix}-{wildcardMatch}");

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(Criteria(claimNumber: $"{prefix}-{literal}"));

        Assert.Equal(literalClaim.ClaimId, Assert.Single(page.Items).ClaimId);
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task Search_CombinesFiltersWithAnd()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        string prefix = UniquePrefix();
        Claim match = await InsertClaimAsync(parties, BaseCreatedOn, c =>
        {
            c.ClaimNumber = $"{prefix}-1";
            c.Status = ClaimStatus.Approved;
            c.IncidentDate = new DateOnly(2026, 2, 1);
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c =>
        {
            c.ClaimNumber = $"{prefix}-2";
            c.Status = ClaimStatus.Rejected;
            c.IncidentDate = new DateOnly(2026, 2, 1);
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(2), c =>
        {
            c.ClaimNumber = $"{prefix}-3";
            c.Status = ClaimStatus.Approved;
            c.IncidentDate = new DateOnly(2026, 8, 1);
        });

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(Criteria(
            parties,
            status: ClaimStatus.Approved,
            from: new DateOnly(2026, 1, 1),
            to: new DateOnly(2026, 3, 1),
            claimNumber: prefix));

        Assert.Equal(match.ClaimId, Assert.Single(page.Items).ClaimId);
    }

    [Fact]
    public async Task Search_OrdersByCreatedOnDescending_ThenClaimNumberDescending()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        string prefix = UniquePrefix();
        Claim oldest = await InsertClaimAsync(parties, BaseCreatedOn, c => c.ClaimNumber = $"{prefix}-Z");
        Claim tieA = await InsertClaimAsync(parties, BaseCreatedOn.AddHours(1), c => c.ClaimNumber = $"{prefix}-A");
        Claim tieB = await InsertClaimAsync(parties, BaseCreatedOn.AddHours(1), c => c.ClaimNumber = $"{prefix}-B");
        Claim newest = await InsertClaimAsync(parties, BaseCreatedOn.AddHours(2), c => c.ClaimNumber = $"{prefix}-M");

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(Criteria(parties));

        Assert.Equal(
            [newest.ClaimId, tieB.ClaimId, tieA.ClaimId, oldest.ClaimId],
            page.Items.Select(i => i.ClaimId));
    }

    [Fact]
    public async Task Search_Paginates_WithTotalsAcrossAllPages()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        List<Claim> claims = await InsertNumberedClaimsAsync(parties, count: 12);
        List<Guid> newestFirst = claims.AsEnumerable().Reverse().Select(c => c.ClaimId).ToList();

        PagedResult<ClaimListItem> first = await _repository.SearchAsync(Criteria(parties, pageNumber: 1, pageSize: 10));
        PagedResult<ClaimListItem> second = await _repository.SearchAsync(Criteria(parties, pageNumber: 2, pageSize: 10));

        Assert.Equal(newestFirst.Take(10), first.Items.Select(i => i.ClaimId));
        Assert.Equal(newestFirst.Skip(10), second.Items.Select(i => i.ClaimId));
        Assert.All([first, second], page =>
        {
            Assert.Equal(12, page.TotalCount);
            Assert.Equal(2, page.TotalPages);
            Assert.Equal(10, page.PageSize);
        });
        Assert.Equal(2, second.PageNumber);
    }

    [Fact]
    public async Task Search_PagePastTheEnd_ReturnsNoItemsButKeepsTotals()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        await InsertNumberedClaimsAsync(parties, count: 3);

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(Criteria(parties, pageNumber: 5, pageSize: 2));

        Assert.Empty(page.Items);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
    }

    [Fact]
    public async Task Search_WithIntMaxValuePageNumber_DoesNotOverflowTheOffset()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        await InsertNumberedClaimsAsync(parties, count: 2);

        PagedResult<ClaimListItem> page = await _repository.SearchAsync(
            Criteria(parties, pageNumber: int.MaxValue, pageSize: ClaimListQuery.MaxPageSize));

        Assert.Empty(page.Items);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(1, page.TotalPages);
        Assert.Equal(int.MaxValue, page.PageNumber);
    }

    [Fact]
    public async Task Search_WithNoMatches_ReturnsEmptyPage()
    {
        PagedResult<ClaimListItem> page = await _repository.SearchAsync(
            new ClaimListCriteria { AdjusterId = Guid.NewGuid(), PageNumber = 1, PageSize = 10 });

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(0, page.TotalPages);
    }

    [Fact]
    public async Task Search_HonoursCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _repository.SearchAsync(new ClaimListCriteria { PageNumber = 1, PageSize = 10 }, cancellation.Token));
    }

    private static ClaimListCriteria Criteria(
        ClaimParties? parties = null,
        ClaimStatus? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? claimNumber = null,
        int pageNumber = 1,
        int pageSize = ClaimListQuery.MaxPageSize) => new()
    {
        AdjusterId = parties?.AdjusterId,
        Status = status,
        IncidentDateFrom = from,
        IncidentDateTo = to,
        ClaimNumberSearch = claimNumber,
        PageNumber = pageNumber,
        PageSize = pageSize
    };

    [Fact]
    public async Task CountByStatus_GroupsTheFilteredClaims_AndIgnoresTheStatusFilter()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        ClaimParties otherParties = await ClaimParties.CreateAsync(_database);
        await InsertClaimAsync(parties, BaseCreatedOn, c => c.Status = ClaimStatus.UnderReview);
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.Status = ClaimStatus.UnderReview);
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(2), c => c.Status = ClaimStatus.Rejected);
        await InsertClaimAsync(otherParties, BaseCreatedOn, c => c.Status = ClaimStatus.Submitted);

        IReadOnlyDictionary<ClaimStatus, int> counts = await _repository.CountByStatusAsync(
            Criteria(parties, status: ClaimStatus.Rejected));

        Assert.Equal(2, counts.Count);
        Assert.Equal(2, counts[ClaimStatus.UnderReview]);
        Assert.Equal(1, counts[ClaimStatus.Rejected]);
    }

    [Fact]
    public async Task CountByStatus_AppliesTheClaimNumberAndDateFilters_LikeTheList()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        string prefix = UniquePrefix();
        await InsertClaimAsync(parties, BaseCreatedOn, c =>
        {
            c.ClaimNumber = $"{prefix}-A";
            c.IncidentDate = new DateOnly(2026, 4, 1);
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c =>
        {
            c.ClaimNumber = $"{prefix}-B";
            c.IncidentDate = new DateOnly(2026, 5, 1);
            c.Status = ClaimStatus.PendingInformation;
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(2), c => c.IncidentDate = new DateOnly(2026, 4, 15));

        ClaimListCriteria criteria = Criteria(claimNumber: prefix, from: new DateOnly(2026, 4, 1), to: new DateOnly(2026, 4, 30));
        IReadOnlyDictionary<ClaimStatus, int> counts = await _repository.CountByStatusAsync(criteria);
        PagedResult<ClaimListItem> page = await _repository.SearchAsync(criteria);

        Assert.Equal(1, Assert.Single(counts).Value);
        Assert.Equal(ClaimStatus.Submitted, counts.Keys.Single());
        Assert.Equal(page.TotalCount, counts.Values.Sum());
    }

    [Fact]
    public async Task CountByStatus_NoMatchingClaims_ReturnsNoEntries()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);

        Assert.Empty(await _repository.CountByStatusAsync(Criteria(parties)));
    }

    [Fact]
    public async Task ExposureByCurrency_GroupsOpenClaimsByCurrency_AndOnlyCompletedPaymentsReduceTheUnpaidAmount()
    {
        ClaimParties gbp = await ClaimParties.CreateAsync(_database);
        ClaimParties eur = gbp with { PolicyId = await _database.InsertPolicyAsync(gbp.ClaimantId, currencyCode: "EUR") };
        ClaimParties otherAdjuster = await ClaimParties.CreateAsync(_database);

        // GBP: three open claims (6,000 liability); approved-unpaid = (1,500 - 500) + (1,200 - 400) = 1,800.
        await InsertClaimAsync(gbp, BaseCreatedOn);
        Claim approved = await InsertClaimAsync(gbp, BaseCreatedOn.AddMinutes(1), c =>
        {
            c.Status = ClaimStatus.Approved;
            c.ApprovedAmount = 1_500m;
        });
        await InsertPaymentAsync(approved.ClaimId, 500m, PaymentStatus.Completed);
        await InsertPaymentAsync(approved.ClaimId, 300m, PaymentStatus.Pending);
        await InsertPaymentAsync(approved.ClaimId, 200m, PaymentStatus.Failed);
        Claim partiallySettled = await InsertClaimAsync(gbp, BaseCreatedOn.AddMinutes(2), c =>
        {
            c.Status = ClaimStatus.PartiallySettled;
            c.ApprovedAmount = 1_200m;
        });
        await InsertPaymentAsync(partiallySettled.ClaimId, 400m, PaymentStatus.Completed);

        // Closed claims are not exposure.
        Claim settled = await InsertClaimAsync(gbp, BaseCreatedOn.AddMinutes(3), c =>
        {
            c.Status = ClaimStatus.Settled;
            c.ApprovedAmount = 2_000m;
        });
        await InsertPaymentAsync(settled.ClaimId, 2_000m, PaymentStatus.Completed);
        await InsertClaimAsync(gbp, BaseCreatedOn.AddMinutes(4), c => c.Status = ClaimStatus.Rejected);

        // EUR: two open claims (4,000 liability); approved-unpaid = 2,500 (the under-review claim counts as 0).
        await InsertClaimAsync(eur, BaseCreatedOn.AddMinutes(5), c =>
        {
            c.Status = ClaimStatus.PartiallyApproved;
            c.EstimatedLiability = 3_000m;
            c.ApprovedAmount = 2_500m;
        });
        await InsertClaimAsync(eur, BaseCreatedOn.AddMinutes(6), c =>
        {
            c.Status = ClaimStatus.UnderReview;
            c.EstimatedLiability = 1_000m;
        });

        // Another adjuster's claim is outside the filter.
        await InsertClaimAsync(otherAdjuster, BaseCreatedOn, c => c.Status = ClaimStatus.UnderReview);

        IReadOnlyList<CurrencyExposure> exposure =
            await _repository.GetExposureByCurrencyAsync(Criteria(gbp, status: ClaimStatus.Rejected));

        Assert.Collection(
            exposure,
            euros =>
            {
                Assert.Equal("EUR", euros.CurrencyCode);
                Assert.Equal(2, euros.OpenClaimCount);
                Assert.Equal(4_000m, euros.TotalEstimatedLiability);
                Assert.Equal(2_500m, euros.ApprovedUnpaidAmount);
            },
            pounds =>
            {
                Assert.Equal("GBP", pounds.CurrencyCode);
                Assert.Equal(3, pounds.OpenClaimCount);
                Assert.Equal(6_000m, pounds.TotalEstimatedLiability);
                Assert.Equal(1_800m, pounds.ApprovedUnpaidAmount);
            });
    }

    [Fact]
    public async Task ExposureByCurrency_AppliesTheClaimNumberAndDateFilters_LikeTheStatusCounts()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        string prefix = UniquePrefix();
        await InsertClaimAsync(parties, BaseCreatedOn, c =>
        {
            c.ClaimNumber = $"{prefix}-A";
            c.IncidentDate = new DateOnly(2026, 4, 1);
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c =>
        {
            c.ClaimNumber = $"{prefix}-B";
            c.IncidentDate = new DateOnly(2026, 5, 1);
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(2), c => c.IncidentDate = new DateOnly(2026, 4, 15));

        ClaimListCriteria criteria = Criteria(claimNumber: prefix, from: new DateOnly(2026, 4, 1), to: new DateOnly(2026, 4, 30));
        CurrencyExposure exposure = Assert.Single(await _repository.GetExposureByCurrencyAsync(criteria));
        IReadOnlyDictionary<ClaimStatus, int> counts = await _repository.CountByStatusAsync(criteria);

        Assert.Equal(1, exposure.OpenClaimCount);
        Assert.Equal(counts.Values.Sum(), exposure.OpenClaimCount);
        Assert.Equal(2_000m, exposure.TotalEstimatedLiability);
    }

    [Fact]
    public async Task ExposureByCurrency_OnlyClosedClaims_ReturnsNoEntries()
    {
        ClaimParties parties = await ClaimParties.CreateAsync(_database);
        await InsertClaimAsync(parties, BaseCreatedOn, c =>
        {
            c.Status = ClaimStatus.Settled;
            c.ApprovedAmount = 2_000m;
        });
        await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(1), c => c.Status = ClaimStatus.Rejected);

        Assert.Empty(await _repository.GetExposureByCurrencyAsync(Criteria(parties)));
    }

    private Task InsertPaymentAsync(Guid claimId, decimal amount, PaymentStatus status) => _database.ExecuteAsync(
        """
        INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate)
        VALUES (NEWID(), @ClaimId, @Amount, @PaymentStatus, SYSUTCDATETIME());
        """,
        new { ClaimId = claimId, Amount = amount, PaymentStatus = (short)status });

    private static string UniquePrefix() => $"T{Guid.NewGuid():N}"[..12];

    /// <summary>Inserts claims one minute apart, oldest first.</summary>
    private async Task<List<Claim>> InsertNumberedClaimsAsync(ClaimParties parties, int count)
    {
        var claims = new List<Claim>();

        for (int index = 0; index < count; index++)
        {
            claims.Add(await InsertClaimAsync(parties, BaseCreatedOn.AddMinutes(index)));
        }

        return claims;
    }

    /// <summary>Inserts a claim and overwrites the database-assigned CreatedOn so ordering is deterministic.</summary>
    private async Task<Claim> InsertClaimAsync(ClaimParties parties, DateTime createdOn, Action<Claim>? customise = null)
    {
        Claim claim = parties.NewClaim();
        customise?.Invoke(claim);

        await using (ProtectYouDbContext insertContext = _database.CreateDbContext())
        {
            await new ClaimRepository(insertContext, TestMappers.Mapper).CreateAsync(claim);
        }

        await _database.ExecuteAsync(
            "UPDATE dbo.Claim SET CreatedOn = @CreatedOn WHERE ClaimId = @ClaimId;",
            new { CreatedOn = createdOn, claim.ClaimId });

        return claim;
    }
}
