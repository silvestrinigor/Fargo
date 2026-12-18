using Fargo.Client.Models;
using Fargo.Web.Common;
using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.Articles;

/// <summary>
/// The editable fields of an article, as the edit form binds them.
/// </summary>
/// <remarks>
/// The limits match the API contract, so most mistakes are caught before a request is sent.
/// </remarks>
public sealed class ArticleEditModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameRequired))]
    [StringLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameTooLong))]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    [StringLength(128, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ExternalIdTooLong))]
    public string? ExternalId { get; set; }

    [Measure(MeasureKind.Mass)]
    public string? Mass { get; set; }

    [Measure(MeasureKind.Length)]
    public string? LengthX { get; set; }

    [Measure(MeasureKind.Length)]
    public string? LengthY { get; set; }

    [Measure(MeasureKind.Length)]
    public string? LengthZ { get; set; }

    [Range(1, 36500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ShelfLifeRange))]
    public int? ShelfLifeDays { get; set; }

    [Range(1, 10, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.UnitValueScoreRange))]
    public int? UnitValueScore { get; set; }

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.ColorFormat))]
    public string? Color { get; set; }

    public List<NamedReference> Partitions { get; set; } = [];

    public static ArticleEditModel From(ArticleDetails details) => new()
    {
        Name = details.Name,
        Description = details.Description,
        ExternalId = details.ExternalId,
        Mass = details.Mass,
        LengthX = details.Lengths.X,
        LengthY = details.Lengths.Y,
        LengthZ = details.Lengths.Z,
        ShelfLifeDays = Measures.ShelfLifeDays(details.ShelfLife),
        UnitValueScore = details.UnitValueScore,
        Color = details.Color,
        Partitions = [.. details.Partitions]
    };

    /// <summary>
    /// The starting point after a partial save: the parts in <paramref name="saved"/> take the edited values, the rest
    /// keep the original ones, so the next save sends only what is still missing.
    /// </summary>
    public static ArticleEditModel WithSaved(
        ArticleEditModel original, ArticleEditModel edited, IReadOnlyCollection<ArticleSavePart> saved)
    {
        var result = (saved.Contains(ArticleSavePart.Fields) ? edited : original).Copy();

        result.Partitions = [.. (saved.Contains(ArticleSavePart.Partitions) ? edited : original).Partitions];

        return result;
    }

    /// <summary>
    /// The original values with only the fields of one topic (<see cref="ArticleTabs"/>) taken from the edited ones.
    /// A save covers one topic at a time.
    /// </summary>
    public static ArticleEditModel WithTopic(ArticleEditModel original, ArticleEditModel edited, string topic)
    {
        var result = original.Copy();

        switch (topic)
        {
            case ArticleTabs.General:
                result.Name = edited.Name;
                result.Description = edited.Description;
                result.ExternalId = edited.ExternalId;
                result.UnitValueScore = edited.UnitValueScore;
                result.Color = edited.Color;
                break;
            case ArticleTabs.Physical:
                result.Mass = edited.Mass;
                result.LengthX = edited.LengthX;
                result.LengthY = edited.LengthY;
                result.LengthZ = edited.LengthZ;
                result.ShelfLifeDays = edited.ShelfLifeDays;
                break;
            case ArticleTabs.Partitions:
                result.Partitions = [.. edited.Partitions];
                break;
        }

        return result;
    }

    public ArticleEditModel Copy() => new()
    {
        Name = Name,
        Description = Description,
        ExternalId = ExternalId,
        Mass = Mass,
        LengthX = LengthX,
        LengthY = LengthY,
        LengthZ = LengthZ,
        ShelfLifeDays = ShelfLifeDays,
        UnitValueScore = UnitValueScore,
        Color = Color,
        Partitions = [.. Partitions]
    };
}

/// <summary>
/// What a save has to send. Each part goes to its own endpoint and is <see langword="null"/> or empty when nothing in
/// it changed. Built for one topic, it holds one part only, so a save is one request.
/// </summary>
/// <remarks>
/// The active state is not part of an edit: it is its own action (<see cref="ArticleService.SetActiveAsync"/>).
/// </remarks>
public sealed record ArticleChanges(
    ArticleUpdateDto? Fields,
    IReadOnlyList<Guid> PartitionsToAdd,
    IReadOnlyList<Guid> PartitionsToRemove)
{
    public bool HasPartitionChanges => PartitionsToAdd.Count > 0 || PartitionsToRemove.Count > 0;

    public bool HasChanges => Fields is not null || HasPartitionChanges;
}

/// <summary>
/// Compares an edited article with the values it started from and builds the requests for what changed.
/// </summary>
/// <remarks>
/// Only changed fields are sent. A cleared optional field sets its <c>Remove*</c> flag, since <c>null</c> means
/// "unchanged" to the API. Text is compared trimmed, and an empty text counts as unset.
/// </remarks>
public static class ArticleChangesBuilder
{
    /// <summary>
    /// The changes of one topic only; edits in other topics are ignored.
    /// </summary>
    public static ArticleChanges Build(ArticleEditModel original, ArticleEditModel edited, string topic)
        => Build(original, ArticleEditModel.WithTopic(original, edited, topic));

    public static ArticleChanges Build(ArticleEditModel original, ArticleEditModel edited)
    {
        var fields = new ArticleUpdateDto();
        var any = false;

        if (Changed(original.Name, edited.Name, out var name) && name is not null)
        {
            fields.Name = name;
            any = true;
        }

        // The API has no flag to clear the description; an empty text clears it.
        if (Changed(original.Description, edited.Description, out var description))
        {
            fields.Description = description ?? string.Empty;
            any = true;
        }

        if (Changed(original.ExternalId, edited.ExternalId, out var externalId))
        {
            if (externalId is null)
            {
                fields.RemoveExternalId = true;
            }
            else
            {
                fields.ExternalId = externalId;
            }

            any = true;
        }

        if (Changed(original.Mass, edited.Mass, out var mass))
        {
            if (mass is null)
            {
                fields.RemoveMass = true;
            }
            else
            {
                fields.Mass = mass;
            }

            any = true;
        }

        var dimension = new ArticleDimensionUpdateDto();
        var anyLength = false;

        if (Changed(original.LengthX, edited.LengthX, out var x))
        {
            if (x is null)
            {
                dimension.RemoveLengthX = true;
            }
            else
            {
                dimension.LengthX = x;
            }

            anyLength = true;
        }

        if (Changed(original.LengthY, edited.LengthY, out var y))
        {
            if (y is null)
            {
                dimension.RemoveLengthY = true;
            }
            else
            {
                dimension.LengthY = y;
            }

            anyLength = true;
        }

        if (Changed(original.LengthZ, edited.LengthZ, out var z))
        {
            if (z is null)
            {
                dimension.RemoveLengthZ = true;
            }
            else
            {
                dimension.LengthZ = z;
            }

            anyLength = true;
        }

        if (anyLength)
        {
            fields.Dimension = dimension;
            any = true;
        }

        if (original.ShelfLifeDays != edited.ShelfLifeDays)
        {
            if (edited.ShelfLifeDays is { } days)
            {
                fields.ShelfLife = Measures.ShelfLifeText(days);
            }
            else
            {
                fields.RemoveShelfLife = true;
            }

            any = true;
        }

        if (original.UnitValueScore != edited.UnitValueScore)
        {
            if (edited.UnitValueScore is { } score)
            {
                fields.UnitValueScore = score;
            }
            else
            {
                fields.RemoveUnitValueScore = true;
            }

            any = true;
        }

        // Colors are compared without case: "#1a2b3c" and "#1A2B3C" are the same color.
        if (!string.Equals(Normalize(original.Color), Normalize(edited.Color), StringComparison.OrdinalIgnoreCase))
        {
            if (Normalize(edited.Color) is { } color)
            {
                fields.Color = color.ToUpperInvariant();
            }
            else
            {
                fields.RemoveColor = true;
            }

            any = true;
        }

        var before = original.Partitions.Select(p => p.Guid).ToHashSet();
        var after = edited.Partitions.Select(p => p.Guid).ToHashSet();

        return new ArticleChanges(
            any ? fields : null,
            [.. after.Except(before)],
            [.. before.Except(after)]);
    }

    private static bool Changed(string? original, string? edited, out string? value)
    {
        value = Normalize(edited);

        return !string.Equals(Normalize(original), value, StringComparison.Ordinal);
    }

    private static string? Normalize(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
