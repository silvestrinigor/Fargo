using Fargo.Application.Common.Exceptions;
using Fargo.Application.Common.Paging;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence;

public static class QueryableExtensions
{
    public static IQueryable<TEntity> WithPagination<TEntity>(
        this IQueryable<TEntity> query,
        Pagination pagination)
        => query
            .Skip(pagination.Skip)
            .Take(pagination.Take);

    /// <summary>
    /// Orders by a whitelisted <see cref="Sort"/>, always appending <paramref name="tiebreaker"/> so pages are
    /// deterministic. Orders by <paramref name="defaultSort"/> when <paramref name="sort"/> is
    /// <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// <paramref name="allowed"/> maps each permitted (lowercased) field name to its key selector, and must
    /// contain the field of <paramref name="defaultSort"/>. A requested field outside it throws
    /// <see cref="InvalidSortFieldFargoApplicationException"/> (surfaced as 400), so callers can never sort by an
    /// arbitrary or untranslatable column. Callers report <c>sort ?? defaultSort</c> in the paged result.
    /// </remarks>
    public static IOrderedQueryable<TEntity> ApplySort<TEntity, TTieKey>(
        this IQueryable<TEntity> query,
        Sort? sort,
        IReadOnlyDictionary<string, Expression<Func<TEntity, object?>>> allowed,
        Sort defaultSort,
        Expression<Func<TEntity, TTieKey>> tiebreaker)
    {
        var requested = sort ?? defaultSort;

        if (!allowed.TryGetValue(requested.Field, out var keySelector))
        {
            throw new InvalidSortFieldFargoApplicationException(requested.Field, allowed.Keys);
        }

        var ordered = requested.Direction == SortDirection.Descending
            ? query.OrderByDescending(keySelector)
            : query.OrderBy(keySelector);

        return ordered.ThenBy(tiebreaker);
    }
}
