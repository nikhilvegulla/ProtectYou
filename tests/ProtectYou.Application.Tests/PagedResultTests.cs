using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Tests;

public sealed class PagedResultTests
{
    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(1, 10, 1)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(12, 10, 2)]
    [InlineData(int.MaxValue, 1, int.MaxValue)]
    [InlineData(int.MaxValue, 100, 21_474_837)]
    public void TotalPages_RoundsUp_WithoutOverflow(int totalCount, int pageSize, int expectedPages)
    {
        var result = new PagedResult<int>([], 1, pageSize, totalCount);

        Assert.Equal(expectedPages, result.TotalPages);
    }

    [Fact]
    public void Constructor_KeepsItemsAndPaging()
    {
        var result = new PagedResult<string>(["a", "b"], 3, 2, 6);

        Assert.Equal(["a", "b"], result.Items);
        Assert.Equal(3, result.PageNumber);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(6, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
    }

    [Fact]
    public void Constructor_RejectsInvalidArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new PagedResult<int>(null!, 1, 10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedResult<int>([], 0, 10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedResult<int>([], 1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PagedResult<int>([], 1, 10, -1));
    }
}
