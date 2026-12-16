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
public sealed class KitAssembleModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.KitArticleRequired))]
    public ArticlePick? Kit { get; set; }

    [MinLength(1, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.KitItemsRequired))]
    public List<ContainerChoice> Components { get; init; } = [];

    public List<NamedReference> Partitions { get; init; } = [];

    public bool HasInput => Kit is not null || Components.Count > 0 || Partitions.Count > 0;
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
