namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// One page of a list, with the totals of the whole list.
/// </summary>
/// <typeparam name="T">Type of the items.</typeparam>
/// <param name="Items">Items of the page. Empty when the page is past the end of the list.</param>
/// <param name="Page">Number of the page, starting at 1.</param>
/// <param name="PageSize">Largest number of items in a page.</param>
/// <param name="TotalCount">Number of items in the whole list.</param>
/// <param name="TotalPages">Number of pages in the whole list, 0 when the list is empty.</param>
public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
