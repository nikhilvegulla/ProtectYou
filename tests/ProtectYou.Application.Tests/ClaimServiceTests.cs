using ProtectYou.Application.DTOs;
using ProtectYou.Application.Services;
using ProtectYou.Application.Tests.Fakes;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class ClaimServiceTests
{
    private readonly FakeClaimRepository _repository = new();
    private readonly ClaimService _service;

    public ClaimServiceTests()
    {
        _service = new ClaimService(_repository, new ClaimListQueryValidator());
    }

    [Fact]
    public async Task ValidQuery_ReturnsTheRepositoryPage()
    {
        var expected = new PagedResult<ClaimListItem>([new ClaimListItem { ClaimNumber = "CLM-1" }], 1, 10, 1);
        _repository.SearchResult = expected;

        ServiceResult<PagedResult<ClaimListItem>> result = await _service.GetClaimsAsync(new ClaimListQuery());

        Assert.True(result.Succeeded);
        Assert.Empty(result.ValidationErrors);
        Assert.Same(expected, result.Value);
    }

    [Fact]
    public async Task DefaultQuery_SearchesFirstPageOfTenWithNoFilters()
    {
        await _service.GetClaimsAsync(new ClaimListQuery());

        ClaimListCriteria criteria = Assert.Single(_repository.SearchCalls).Criteria;
        Assert.Null(criteria.AdjusterId);
        Assert.Null(criteria.Status);
        Assert.Null(criteria.IncidentDateFrom);
        Assert.Null(criteria.IncidentDateTo);
        Assert.Null(criteria.ClaimNumberSearch);
        Assert.Equal(1, criteria.PageNumber);
        Assert.Equal(10, criteria.PageSize);
        Assert.Equal(0, criteria.Offset);
    }

    [Fact]
    public async Task Filters_ArePassedToTheRepository()
    {
        Guid adjusterId = Guid.NewGuid();
        var query = new ClaimListQuery
        {
            AdjusterId = adjusterId,
            ClaimStatus = ClaimStatus.PendingInformation,
            IncidentDateFrom = new DateOnly(2026, 1, 1),
            IncidentDateTo = new DateOnly(2026, 2, 1),
            ClaimNumber = "CLM-12",
            PageNumber = 3,
            PageSize = 25
        };

        await _service.GetClaimsAsync(query);

        ClaimListCriteria criteria = Assert.Single(_repository.SearchCalls).Criteria;
        Assert.Equal(adjusterId, criteria.AdjusterId);
        Assert.Equal(ClaimStatus.PendingInformation, criteria.Status);
        Assert.Equal(new DateOnly(2026, 1, 1), criteria.IncidentDateFrom);
        Assert.Equal(new DateOnly(2026, 2, 1), criteria.IncidentDateTo);
        Assert.Equal("CLM-12", criteria.ClaimNumberSearch);
        Assert.Equal(3, criteria.PageNumber);
        Assert.Equal(25, criteria.PageSize);
        Assert.Equal(50, criteria.Offset);
    }

    [Theory]
    [InlineData("  CLM-12  ", "CLM-12")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task ClaimNumber_IsTrimmed_AndBlankMeansNoSearch(string? claimNumber, string? expected)
    {
        await _service.GetClaimsAsync(new ClaimListQuery { ClaimNumber = claimNumber });

        Assert.Equal(expected, Assert.Single(_repository.SearchCalls).Criteria.ClaimNumberSearch);
    }

    [Fact]
    public async Task InvalidQuery_ReturnsErrors_AndDoesNotQueryTheRepository()
    {
        ServiceResult<PagedResult<ClaimListItem>> result =
            await _service.GetClaimsAsync(new ClaimListQuery { PageSize = 0 });

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        Assert.Contains(nameof(ClaimListQuery.PageSize), result.ValidationErrors.Keys);
        Assert.Empty(_repository.SearchCalls);
    }

    [Fact]
    public async Task IntMaxValuePageNumber_ComputesOffsetWithoutOverflow()
    {
        await _service.GetClaimsAsync(new ClaimListQuery { PageNumber = int.MaxValue, PageSize = 100 });

        ClaimListCriteria criteria = Assert.Single(_repository.SearchCalls).Criteria;
        Assert.Equal(214_748_364_600L, criteria.Offset);
        Assert.True(criteria.Offset > 0);
    }

    [Fact]
    public async Task CancellationToken_IsPassedToTheRepository()
    {
        using var cancellation = new CancellationTokenSource();

        await _service.GetClaimsAsync(new ClaimListQuery(), cancellation.Token);

        Assert.Equal(cancellation.Token, Assert.Single(_repository.SearchCalls).CancellationToken);
    }

    [Fact]
    public async Task StatusCounts_ReturnEveryStatusInEnumOrder_ZeroFilled_WithTheTotal()
    {
        _repository.CountResult = new Dictionary<ClaimStatus, int>
        {
            [ClaimStatus.UnderReview] = 3,
            [ClaimStatus.Settled] = 2
        };

        ServiceResult<ClaimStatusCounts> result = await _service.GetStatusCountsAsync(new ClaimStatusCountQuery());

        Assert.True(result.Succeeded);
        Assert.Equal(5, result.Value!.TotalCount);
        Assert.Equal(Enum.GetValues<ClaimStatus>(), result.Value.Counts.Select(c => c.Status));
        Assert.Equal(3, result.Value.Counts.Single(c => c.Status == ClaimStatus.UnderReview).Count);
        Assert.Equal(2, result.Value.Counts.Single(c => c.Status == ClaimStatus.Settled).Count);
        Assert.Equal(5, result.Value.Counts.Sum(c => c.Count));
    }

    [Fact]
    public async Task StatusCounts_PassFiltersWithoutStatus_AndTrimTheClaimNumber()
    {
        Guid adjusterId = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();

        await _service.GetStatusCountsAsync(
            new ClaimStatusCountQuery
            {
                AdjusterId = adjusterId,
                IncidentDateFrom = new DateOnly(2026, 1, 1),
                IncidentDateTo = new DateOnly(2026, 6, 30),
                ClaimNumber = "  CLM-1  "
            },
            cancellation.Token);

        (ClaimListCriteria criteria, CancellationToken token) = Assert.Single(_repository.CountCalls);
        Assert.Equal(adjusterId, criteria.AdjusterId);
        Assert.Null(criteria.Status);
        Assert.Equal(new DateOnly(2026, 1, 1), criteria.IncidentDateFrom);
        Assert.Equal(new DateOnly(2026, 6, 30), criteria.IncidentDateTo);
        Assert.Equal("CLM-1", criteria.ClaimNumberSearch);
        Assert.Equal(cancellation.Token, token);
        Assert.Empty(_repository.SearchCalls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task StatusCounts_BlankClaimNumber_MeansNoSearch(string? claimNumber)
    {
        await _service.GetStatusCountsAsync(new ClaimStatusCountQuery { ClaimNumber = claimNumber });

        Assert.Null(Assert.Single(_repository.CountCalls).Criteria.ClaimNumberSearch);
    }

    [Fact]
    public async Task StatusCounts_InvalidQuery_ReturnsErrors_AndDoesNotQueryTheRepository()
    {
        ServiceResult<ClaimStatusCounts> result = await _service.GetStatusCountsAsync(new ClaimStatusCountQuery
        {
            IncidentDateFrom = new DateOnly(2026, 2, 1),
            IncidentDateTo = new DateOnly(2026, 1, 1)
        });

        Assert.False(result.Succeeded);
        Assert.Contains(nameof(ClaimListQuery.IncidentDateTo), result.ValidationErrors.Keys);
        Assert.Empty(_repository.CountCalls);
    }

    [Fact]
    public async Task StatusCounts_NullQuery_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.GetStatusCountsAsync(null!));
    }

    [Fact]
    public async Task Exposure_ReturnsTheRepositoryFiguresPerCurrency()
    {
        CurrencyExposure[] expected =
        [
            new() { CurrencyCode = "EUR", OpenClaimCount = 2, TotalEstimatedLiability = 4_000m, ApprovedUnpaidAmount = 2_500m },
            new() { CurrencyCode = "GBP", OpenClaimCount = 3, TotalEstimatedLiability = 6_000m, ApprovedUnpaidAmount = 1_800m }
        ];
        _repository.ExposureResult = expected;

        ServiceResult<ClaimExposureSummary> result = await _service.GetExposureSummaryAsync(new ClaimStatusCountQuery());

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.Value!.Currencies);
    }

    [Fact]
    public async Task Exposure_NoOpenClaims_ReturnsAnEmptyList()
    {
        ServiceResult<ClaimExposureSummary> result = await _service.GetExposureSummaryAsync(new ClaimStatusCountQuery());

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!.Currencies);
    }

    [Fact]
    public async Task Exposure_PassesTheSameFiltersAsStatusCounts_WithoutStatus()
    {
        Guid adjusterId = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();

        await _service.GetExposureSummaryAsync(
            new ClaimStatusCountQuery
            {
                AdjusterId = adjusterId,
                IncidentDateFrom = new DateOnly(2026, 1, 1),
                IncidentDateTo = new DateOnly(2026, 6, 30),
                ClaimNumber = "  CLM-1  "
            },
            cancellation.Token);

        (ClaimListCriteria criteria, CancellationToken token) = Assert.Single(_repository.ExposureCalls);
        Assert.Equal(adjusterId, criteria.AdjusterId);
        Assert.Null(criteria.Status);
        Assert.Equal(new DateOnly(2026, 1, 1), criteria.IncidentDateFrom);
        Assert.Equal(new DateOnly(2026, 6, 30), criteria.IncidentDateTo);
        Assert.Equal("CLM-1", criteria.ClaimNumberSearch);
        Assert.Equal(cancellation.Token, token);
        Assert.Empty(_repository.CountCalls);
        Assert.Empty(_repository.SearchCalls);
    }

    [Fact]
    public async Task Exposure_InvalidQuery_ReturnsErrors_AndDoesNotQueryTheRepository()
    {
        ServiceResult<ClaimExposureSummary> result = await _service.GetExposureSummaryAsync(new ClaimStatusCountQuery
        {
            IncidentDateFrom = new DateOnly(2026, 2, 1),
            IncidentDateTo = new DateOnly(2026, 1, 1)
        });

        Assert.False(result.Succeeded);
        Assert.Contains(nameof(ClaimListQuery.IncidentDateTo), result.ValidationErrors.Keys);
        Assert.Empty(_repository.ExposureCalls);
    }

    [Fact]
    public async Task Exposure_NullQuery_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.GetExposureSummaryAsync(null!));
    }

    [Fact]
    public async Task NullQuery_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.GetClaimsAsync(null!));
    }
}
