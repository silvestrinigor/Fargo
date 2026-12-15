using System.ComponentModel.DataAnnotations;
using Fargo.Client.Models;
using Fargo.Web.Resources;

namespace Fargo.Web.Partitions;

/// <summary>
/// The editable fields of a partition, as the edit form binds them.
/// </summary>
/// <remarks>
/// The limits match the API contract. The parent is its own topic: it goes to its own endpoint and permission.
/// </remarks>
public sealed class PartitionEditModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameRequired))]
    [StringLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameTooLong))]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    /// <summary><see langword="null"/> only for the global partition, which has no parent.</summary>
    public Guid? ParentGuid { get; set; }

    public static PartitionEditModel From(PartitionItem partition) => new()
    {
        Name = partition.Name,
        Description = partition.Description,
        ParentGuid = partition.ParentGuid
    };

    /// <summary>
    /// The original values with only the fields of one topic (<see cref="PartitionTabs"/>) taken from the edited ones.
    /// </summary>
    public static PartitionEditModel WithTopic(PartitionEditModel original, PartitionEditModel edited, string topic)
    {
        var result = original.Copy();

        switch (topic)
        {
            case PartitionTabs.General:
                result.Name = edited.Name;
                result.Description = edited.Description;
                break;
            case PartitionTabs.Hierarchy:
                result.ParentGuid = edited.ParentGuid;
                break;
        }

        return result;
    }

    /// <summary>
    /// The starting point after a partial save: the saved parts take the edited values, so a retry sends only what is
    /// still missing.
    /// </summary>
    public static PartitionEditModel WithSaved(
        PartitionEditModel original, PartitionEditModel edited, IReadOnlyCollection<PartitionSavePart> saved)
    {
        var result = (saved.Contains(PartitionSavePart.Fields) ? edited : original).Copy();

        result.ParentGuid = (saved.Contains(PartitionSavePart.Parent) ? edited : original).ParentGuid;

        return result;
    }

    public PartitionEditModel Copy() => new()
    {
        Name = Name,
        Description = Description,
        ParentGuid = ParentGuid
    };
}

/// <summary>
/// What a partition save has to send: the name and description to <c>PATCH</c>, the parent to <c>PUT .../parent</c>.
/// Each is <see langword="null"/> when it did not change.
/// </summary>
public sealed record PartitionChanges(PartitionUpdateDto? Fields, Guid? NewParentGuid)
{
    public bool HasChanges => Fields is not null || NewParentGuid is not null;
}

/// <summary>
/// Compares an edited partition with the values it started from and builds the requests for what changed.
/// </summary>
/// <remarks>
/// Text is compared trimmed. The API has no flag to clear the description; an empty text clears it.
/// </remarks>
public static class PartitionChangesBuilder
{
    public static PartitionChanges Build(PartitionEditModel original, PartitionEditModel edited, string topic)
        => Build(original, PartitionEditModel.WithTopic(original, edited, topic));

    public static PartitionChanges Build(PartitionEditModel original, PartitionEditModel edited)
    {
        var fields = new PartitionUpdateDto();
        var any = false;

        if (Changed(original.Name, edited.Name, out var name) && name is not null)
        {
            fields.Name = name;
            any = true;
        }

        if (Changed(original.Description, edited.Description, out var description))
        {
            fields.Description = description ?? string.Empty;
            any = true;
        }

        var parent = edited.ParentGuid is { } p && p != original.ParentGuid ? p : (Guid?)null;

        return new PartitionChanges(any ? fields : null, parent);
    }

    private static bool Changed(string? original, string? edited, out string? value)
    {
        value = Normalize(edited);

        return !string.Equals(Normalize(original), value, StringComparison.Ordinal);
    }

    private static string? Normalize(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>
/// What a new partition needs: a name and a parent. The description is optional.
/// </summary>
public sealed class PartitionCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameRequired))]
    [StringLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameTooLong))]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ParentPartitionRequired))]
    public Guid? ParentGuid { get; set; }

    public bool HasInput => !string.IsNullOrWhiteSpace(Name) || !string.IsNullOrWhiteSpace(Description);
}
