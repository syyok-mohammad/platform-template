using Microsoft.EntityFrameworkCore;

namespace Skeleton.BuildingBlocks.Persistence;

public static class PagingExtensions
{
    /// <summary>Counts, then reads one page in the database (Skip/Take) and maps the rows to DTOs. Sort the query before calling.</summary>
    public static async Task<PagedResult<TDto>> ToPagedAsync<TRow, TDto>(this IQueryable<TRow> query, PageQuery page, Func<TRow, TDto> map,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(map);
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await query.Skip(page.Skip).Take(page.Size).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedResult<TDto>([.. rows.Select(map)], total, page.Number, page.Size);
    }

    /// <summary>Applies ascending or descending order by a key.</summary>
    public static IOrderedQueryable<T> SortBy<T, TKey>(this IQueryable<T> query, System.Linq.Expressions.Expression<Func<T, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : Queryable.OrderBy(query, key);
}
