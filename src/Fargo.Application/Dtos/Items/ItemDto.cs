using Fargo.Core.Entities.Items;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Items;

/// <param name="Status">A lost item keeps its container and position but does not count as stock.</param>
/// <param name="ProducedAt">When the unit was produced, if it was given when the item was created.</param>
/// <param name="ExpiresAt">
/// <paramref name="ProducedAt"/> plus the shelf life of the article. <see langword="null"/> when the item does not expire:
/// it has no production date or its article has no shelf life.
/// </param>
public sealed record ItemDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid? ParentContainerGuid,
    bool IsFixed,
    IReadOnlyCollection<Guid> Partitions,
    ItemStatus Status = ItemStatus.Active,
    DateTimeOffset? ProducedAt = null,
    DateTimeOffset? ExpiresAt = null
);

public static class ItemDtoMappings
{
    public static readonly Expression<Func<Item, ItemDto>> Projection = item => new ItemDto(
        item.Guid,
        item.ArticleGuid,
        item.ParentItemContainerGuid,
        item.IsFixed,
        item.Partitions.Select(partition => partition.PartitionGuid).ToArray(),
        item.Status,
        item.ProducedAt,
        item.ExpiresAt
    );
}
