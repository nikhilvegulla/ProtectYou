namespace ProtectYou.Application.DTOs;

/// <summary>One page of results plus the totals needed to render pagination.</summary>
public sealed class PagedResult<T>
{
    public PagedResult(IReadOnlyList<T> items, int pageNumber, int pageSize, int totalCount)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);

        Items = items;
        PageNumber = pageNumber;
        PageSize = pageSize;
        TotalCount = totalCount;
        TotalPages = (int)(((long)totalCount + pageSize - 1) / pageSize);
    }

    public IReadOnlyList<T> Items { get; }

    public int PageNumber { get; }

    public int PageSize { get; }

    /// <summary>Number of rows matching the filters across all pages.</summary>
    public int TotalCount { get; }

    /// <summary>0 when nothing matches.</summary>
    public int TotalPages { get; }
}
