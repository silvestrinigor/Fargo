using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Informations;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.Items;

/// <param name="Name">The item's own optional name, empty when it has none.</param>
/// <param name="Status">A lost item keeps its container and position but does not count as stock.</param>
/// <param name="ProducedAt">When the unit was produced, if it was given when the item was created.</param>
/// <param name="ExpiresAt">
/// <paramref name="ProducedAt"/> plus the shelf life of the article. <see langword="null"/> when the item does not expire:
/// it has no production date or its article has no shelf life.
/// </param>
/// <param name="InsideLostContainer">
/// <see langword="true"/> when the item sits, directly or nested, inside a container that is lost, so it does not
/// count as stock even if its own status is active. Worked out from the current container tree, not stored.
/// </param>
/// <param name="IsContainer">
/// <see langword="true"/> when the article of the item is a container, so other items can be placed inside it.
/// </param>
public sealed record ItemDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid? ParentContainerGuid,
    bool IsFixed,
    IReadOnlyCollection<Guid> Partitions,
    Name? Name,
    Description Description,
    ItemStatus Status = ItemStatus.Active,
    DateTimeOffset? ProducedAt = null,
    DateTimeOffset? ExpiresAt = null,
    bool InsideLostContainer = false,
    bool IsContainer = false
);

public static class ItemDtoMappings
{
    public static readonly Expression<Func<Item, ItemDto>> Projection = item => new ItemDto(
        item.Guid,
        item.ArticleGuid,
        item.ParentItemContainerGuid,
        item.IsFixed,
        item.Partitions.Select(partition => partition.PartitionGuid).ToArray(),
        item.Name,
        item.Description,
        item.Status,
        item.ProducedAt,
        item.ExpiresAt,
        false,
        item.Article.ArticleType == ArticleType.Container
    );
}
