namespace Fargo.Core.Entities.Items;

/// <param name="Status">The item's own status. A consumed item is a kit component, not stock.</param>
public sealed record ContainedItem(Guid ItemGuid, Guid ArticleGuid, Guid ParentItemGuid, ItemStatus Status);

