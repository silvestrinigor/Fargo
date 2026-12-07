namespace Fargo.Core.Entities.Items;

public sealed record ContainedItem(Guid ItemGuid, Guid ArticleGuid, Guid ParentItemGuid);
