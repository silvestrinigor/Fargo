using Fargo.Core.Entities.Items;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Items;

/// <summary>
/// What an item list returns: the item's own columns, without its partitions and the lost-container flag.
/// <see cref="ItemDto"/>, from the get-by-guid query, has the rest.
/// </summary>
/// <param name="Status">A lost item keeps its container and position but does not count as stock.</param>
/// <param name="ProducedAt">When the unit was produced, if it was given when the item was created.</param>
/// <param name="ExpiresAt">
/// <see langword="null"/> when the item does not expire: it has no production date or its article has no shelf life.
/// </param>
public sealed record ItemSummaryDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid? ParentContainerGuid,
    bool IsFixed,
    ItemStatus Status,
    DateTimeOffset? ProducedAt,
    DateTimeOffset? ExpiresAt
);

public static class ItemSummaryDtoMappings
{
    /// <summary>
    /// Expression tree, so the query provider can translate it to SQL. It reads only the item's own columns.
    /// </summary>
    public static readonly Expression<Func<Item, ItemSummaryDto>> Projection = item => new ItemSummaryDto(
        item.Guid,
        item.ArticleGuid,
        item.ParentItemContainerGuid,
        item.IsFixed,
        item.Status,
        item.ProducedAt,
        item.ExpiresAt
    );
}
