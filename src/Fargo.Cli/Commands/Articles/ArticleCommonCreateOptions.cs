using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// The options every <c>article create</c> subcommand shares. It owns the common
/// <see cref="Option"/> objects, adds them to a subcommand, parses them into raw values and
/// builds the shared <see cref="ArticleDimensionDto"/>; each subcommand builds its own typed
/// DTO and per-type mass object from those values.
/// </summary>
internal sealed class ArticleCommonCreateOptions
{
    public Option<string> Name { get; } = new("--name")
    {
        Description = "Name of the article.",
        Required = true
    };

    public Option<string?> Description { get; } = new("--description")
    {
        Description = "Optional description of the article."
    };

    public Option<string?> ShelfLife { get; } = new("--shelf-life")
    {
        Description = "Optional shelf life (e.g. an ISO-8601 duration like 'P30D')."
    };

    public Option<int?> UnitValueScore { get; } = new("--unit-value-score")
    {
        Description = "Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion you choose), not a priority."
    };

    public Option<string?> Color { get; } = new("--color")
    {
        Description = "Optional color of the article (e.g. a hex code like '#FF0000')."
    };

    public Option<string?> Mass { get; } = new("--mass")
    {
        Description = "Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case)."
    };

    public Option<string?> LengthX { get; } = new("--length-x")
    {
        Description = "Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case)."
    };

    public Option<string?> LengthY { get; } = new("--length-y")
    {
        Description = "Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case)."
    };

    public Option<string?> LengthZ { get; } = new("--length-z")
    {
        Description = "Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case)."
    };

    public Option<string?> ExternalId { get; } = new("--external-id")
    {
        Description = "Optional identifier of the article in another system, such as a barcode. Must be unique among articles."
    };

    public Option<Guid[]?> Partitions { get; } = new("--partitions")
    {
        Description = "Partition GUIDs to associate the article with (space-separated).",
        AllowMultipleArgumentsPerToken = true
    };

    public void AddTo(Command command)
    {
        command.Add(Name);
        command.Add(Description);
        command.Add(ShelfLife);
        command.Add(UnitValueScore);
        command.Add(Color);
        command.Add(Mass);
        command.Add(LengthX);
        command.Add(LengthY);
        command.Add(LengthZ);
        command.Add(ExternalId);
        command.Add(Partitions);
    }

    public ArticleCommonCreateValues Parse(ParseResult parseResult) => new(
        Name: parseResult.GetValue(Name)!,
        Description: parseResult.GetValue(Description),
        ShelfLife: parseResult.GetValue(ShelfLife),
        UnitValueScore: parseResult.GetValue(UnitValueScore),
        Color: parseResult.GetValue(Color),
        Mass: parseResult.GetValue(Mass),
        LengthX: parseResult.GetValue(LengthX),
        LengthY: parseResult.GetValue(LengthY),
        LengthZ: parseResult.GetValue(LengthZ),
        ExternalId: parseResult.GetValue(ExternalId),
        Partitions: parseResult.GetValue(Partitions));

    // Dimension is the shared ArticleDimensionDto across every create DTO, so building it lives here.
    public static ArticleDimensionDto? BuildDimension(string? lengthX, string? lengthY, string? lengthZ)
    {
        if (lengthX is null && lengthY is null && lengthZ is null)
        {
            return null;
        }

        var dimension = new ArticleDimensionDto();

        if (lengthX is not null)
        {
            var (value, unit) = MeasureParser.ParseMeasure(lengthX, "--length-x");
            dimension.LengthX = new ArticleDimensionDto_lengthX { Value = value, Unit = unit };
        }

        if (lengthY is not null)
        {
            var (value, unit) = MeasureParser.ParseMeasure(lengthY, "--length-y");
            dimension.LengthY = new ArticleDimensionDto_lengthY { Value = value, Unit = unit };
        }

        if (lengthZ is not null)
        {
            var (value, unit) = MeasureParser.ParseMeasure(lengthZ, "--length-z");
            dimension.LengthZ = new ArticleDimensionDto_lengthZ { Value = value, Unit = unit };
        }

        return dimension;
    }
}

/// <summary>
/// The raw, unparsed common option values; measures stay as strings so each subcommand can build
/// its own per-type mass object.
/// </summary>
internal readonly record struct ArticleCommonCreateValues(
    string Name,
    string? Description,
    string? ShelfLife,
    int? UnitValueScore,
    string? Color,
    string? Mass,
    string? LengthX,
    string? LengthY,
    string? LengthZ,
    string? ExternalId,
    Guid[]? Partitions)
{
    public List<Guid?>? PartitionsToAdd => Partitions?.Select(g => (Guid?)g).ToList();
}
