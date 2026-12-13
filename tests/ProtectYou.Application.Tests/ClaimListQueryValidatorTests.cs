using ProtectYou.Application.DTOs;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Tests;

public sealed class ClaimListQueryValidatorTests
{
    private readonly ClaimListQueryValidator _validator = new();

    [Fact]
    public void DefaultQuery_IsValid()
    {
        Assert.Empty(_validator.Validate(new ClaimListQuery()));
    }

    [Fact]
    public void FullyPopulatedQuery_AtTheLimits_IsValid()
    {
        var query = new ClaimListQuery
        {
            AdjusterId = Guid.NewGuid(),
            ClaimStatus = ClaimStatus.Settled,
            IncidentDateFrom = new DateOnly(2026, 4, 1),
            IncidentDateTo = new DateOnly(2026, 4, 1),
            ClaimNumber = $"  {new string('C', ClaimListQuery.ClaimNumberMaxLength)}  ",
            PageNumber = int.MaxValue,
            PageSize = ClaimListQuery.MaxPageSize
        };

        Assert.Empty(_validator.Validate(query));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void PageNumber_BelowOne_IsInvalid(int pageNumber)
    {
        AssertSingleError(new ClaimListQuery { PageNumber = pageNumber }, nameof(ClaimListQuery.PageNumber));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(ClaimListQuery.MaxPageSize + 1)]
    [InlineData(int.MaxValue)]
    public void PageSize_OutsideOneToMax_IsInvalid(int pageSize)
    {
        AssertSingleError(new ClaimListQuery { PageSize = pageSize }, nameof(ClaimListQuery.PageSize));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(ClaimListQuery.MaxPageSize)]
    public void PageSize_AtBounds_IsValid(int pageSize)
    {
        Assert.Empty(_validator.Validate(new ClaimListQuery { PageSize = pageSize }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(-1)]
    public void ClaimStatus_NotDefined_IsInvalid(int status)
    {
        AssertSingleError(
            new ClaimListQuery { ClaimStatus = (ClaimStatus)status },
            nameof(ClaimListQuery.ClaimStatus));
    }

    [Fact]
    public void IncidentDateFrom_AfterIncidentDateTo_IsInvalid()
    {
        var query = new ClaimListQuery
        {
            IncidentDateFrom = new DateOnly(2026, 5, 2),
            IncidentDateTo = new DateOnly(2026, 5, 1)
        };

        AssertSingleError(query, nameof(ClaimListQuery.IncidentDateTo));
    }

    [Fact]
    public void OnlyOneIncidentDateBound_IsValid()
    {
        Assert.Empty(_validator.Validate(new ClaimListQuery { IncidentDateFrom = new DateOnly(2026, 5, 2) }));
        Assert.Empty(_validator.Validate(new ClaimListQuery { IncidentDateTo = new DateOnly(2026, 5, 1) }));
    }

    [Fact]
    public void ClaimNumber_LongerThanMaxAfterTrimming_IsInvalid()
    {
        AssertSingleError(
            new ClaimListQuery { ClaimNumber = new string('C', ClaimListQuery.ClaimNumberMaxLength + 1) },
            nameof(ClaimListQuery.ClaimNumber));
    }

    [Fact]
    public void AdjusterId_EmptyGuid_IsInvalid()
    {
        AssertSingleError(new ClaimListQuery { AdjusterId = Guid.Empty }, nameof(ClaimListQuery.AdjusterId));
    }

    [Fact]
    public void MultipleProblems_AreAllReported()
    {
        var query = new ClaimListQuery { PageNumber = 0, PageSize = 0, AdjusterId = Guid.Empty };

        IReadOnlyDictionary<string, string[]> errors = _validator.Validate(query);

        Assert.Equal(
            [nameof(ClaimListQuery.AdjusterId), nameof(ClaimListQuery.PageNumber), nameof(ClaimListQuery.PageSize)],
            errors.Keys.Order());
    }

    [Fact]
    public void StatusCountQuery_Default_And_AtTheLimits_IsValid()
    {
        Assert.Empty(_validator.Validate(new ClaimStatusCountQuery()));
        Assert.Empty(_validator.Validate(new ClaimStatusCountQuery
        {
            AdjusterId = Guid.NewGuid(),
            IncidentDateFrom = new DateOnly(2026, 4, 1),
            IncidentDateTo = new DateOnly(2026, 4, 1),
            ClaimNumber = $"  {new string('C', ClaimListQuery.ClaimNumberMaxLength)}  "
        }));
    }

    [Fact]
    public void StatusCountQuery_UsesTheSameFilterRulesAsTheList()
    {
        IReadOnlyDictionary<string, string[]> errors = _validator.Validate(new ClaimStatusCountQuery
        {
            AdjusterId = Guid.Empty,
            IncidentDateFrom = new DateOnly(2026, 4, 2),
            IncidentDateTo = new DateOnly(2026, 4, 1),
            ClaimNumber = new string('C', ClaimListQuery.ClaimNumberMaxLength + 1)
        });

        Assert.Equal(
            new[] { nameof(ClaimListQuery.AdjusterId), nameof(ClaimListQuery.ClaimNumber), nameof(ClaimListQuery.IncidentDateTo) },
            errors.Keys.Order());
    }

    [Fact]
    public void StatusCountQuery_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _validator.Validate((ClaimStatusCountQuery)null!));
    }

    private void AssertSingleError(ClaimListQuery query, string expectedKey)
    {
        KeyValuePair<string, string[]> error = Assert.Single(_validator.Validate(query));
        Assert.Equal(expectedKey, error.Key);
        Assert.NotEmpty(Assert.Single(error.Value));
    }
}
