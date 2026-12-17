using System.ComponentModel.DataAnnotations;
using Fargo.Web.Articles;
using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Items;

/// <summary>
/// A container chosen as the place of an item, with the label it is shown by.
/// </summary>
public sealed record ContainerChoice(Guid Guid, string Label);

/// <summary>
/// What a new item needs: its article. The container, production date and partitions are optional.
/// </summary>
public sealed class ItemCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ArticleRequired))]
    public ArticlePick? Article { get; set; }

    public ContainerChoice? Container { get; set; }

    /// <summary>The item is produced at the moment it is created; otherwise <see cref="ProducedOn"/> applies.</summary>
    public bool ProducedNow { get; set; } = true;

    public DateTime? ProducedOn { get; set; }

    public List<NamedReference> Partitions { get; init; } = [];

    public bool HasInput => Article is not null || Container is not null || Partitions.Count > 0 || !ProducedNow;
}

/// <summary>
/// What an assembled kit needs: the kit article and the component items, which go inside the new kit item.
/// </summary>
/// <remarks>
/// A cross-mode pack (an entity-tracked pack of an event-tracked source) is assembled differently: instead of
/// component items it consumes event stock from a chosen container. <see cref="CrossMode"/> is set by the panel and
/// decides which shape is sent.
/// </remarks>
public sealed class KitAssembleModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.KitArticleRequired))]
    public ArticlePick? Kit { get; set; }

    [MinLength(1, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.KitItemsRequired))]
    public List<ContainerChoice> Components { get; init; } = [];

    /// <summary>Whether the chosen pack converts event stock into a pack item, instead of taking component items.</summary>
    public bool CrossMode { get; set; }

    /// <summary>The container holding the source event stock and where the new pack item is placed. Cross-mode only.</summary>
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ContainerRequired))]
    public ContainerChoice? Container { get; set; }

    /// <summary>A consumed pack item to restore instead of creating a new one. Cross-mode only; unset creates a new item.</summary>
    public Guid? RestoreItemGuid { get; set; }

    public List<NamedReference> Partitions { get; init; } = [];

    public bool HasInput => Kit is not null || Components.Count > 0 || Container is not null || Partitions.Count > 0;
}

/// <summary>
/// The editable part of an item: its partitions. The rest changes through its own actions.
/// </summary>
public sealed class ItemEditModel
{
    public List<NamedReference> Partitions { get; init; } = [];

    public static ItemEditModel From(ItemDetails item) => new() { Partitions = [.. item.Partitions] };

    public ItemEditModel Copy() => new() { Partitions = [.. Partitions] };

    public static (IReadOnlyCollection<Guid> Add, IReadOnlyCollection<Guid> Remove) Changes(ItemEditModel original, ItemEditModel edited)
    {
        var before = original.Partitions.Select(p => p.Guid).ToHashSet();
        var after = edited.Partitions.Select(p => p.Guid).ToHashSet();

        return (after.Except(before).ToList(), before.Except(after).ToList());
    }

    public static bool HasChanges(ItemEditModel original, ItemEditModel edited)
        => Changes(original, edited) is var (add, remove) && add.Count + remove.Count > 0;
}
