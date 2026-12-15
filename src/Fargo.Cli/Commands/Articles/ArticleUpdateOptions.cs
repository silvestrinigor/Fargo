using Fargo.Client.Models;
using System.CommandLine;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Declares the options that map onto <see cref="ArticleUpdateDto"/> and builds the DTO from a
/// parse result. Shared by <c>update</c> and <c>update-by-external-id</c> so both expose an identical
/// surface.
/// </summary>
internal sealed class ArticleUpdateOptions
{
    public Option<string?> Name { get; } = new("--name")
    {
        Description = "New name for the article."
    };

    public Option<string?> Description { get; } = new("--description")
    {
        Description = "New description. Leaves the existing value unchanged when omitted."
    };

    public Option<string?> ShelfLife { get; } = new("--shelf-life")
    {
        Description = "New shelf life (e.g. 'P30D'). Leaves the existing value unchanged when omitted."
    };

    public Option<bool> RemoveShelfLife { get; } = new("--remove-shelf-life")
    {
        Description = "Clear the existing shelf life. Takes precedence over --shelf-life."
    };

    public Option<int?> UnitValueScore { get; } = new("--unit-value-score")
    {
        Description = "New relative value of one unit, from 1 to 10. Leaves the existing value unchanged when omitted."
    };

    public Option<bool> RemoveUnitValueScore { get; } = new("--remove-unit-value-score")
    {
        Description = "Clear the existing unit value score. Takes precedence over --unit-value-score."
    };

    public Option<string?> Mass { get; } = new("--mass")
    {
        Description = "New mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case). Leaves the existing value unchanged when omitted."
    };

    public Option<bool> RemoveMass { get; } = new("--remove-mass")
    {
        Description = "Clear the existing mass. Takes precedence over --mass."
    };

    public Option<string?> LengthX { get; } = new("--length-x")
    {
        Description = "New dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case)."
    };

    public Option<string?> LengthY { get; } = new("--length-y")
    {
        Description = "New dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case)."
    };

    public Option<string?> LengthZ { get; } = new("--length-z")
    {
        Description = "New dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case)."
    };

    public Option<bool> RemoveLengthX { get; } = new("--remove-length-x")
    {
        Description = "Clear the existing X dimension. Takes precedence over --length-x."
    };

    public Option<bool> RemoveLengthY { get; } = new("--remove-length-y")
    {
        Description = "Clear the existing Y dimension. Takes precedence over --length-y."
    };

    public Option<bool> RemoveLengthZ { get; } = new("--remove-length-z")
    {
        Description = "Clear the existing Z dimension. Takes precedence over --length-z."
    };

    public Option<string?> ExternalId { get; } = new("--external-id")
    {
        Description = "New external id. Leaves the existing external id unchanged when omitted."
    };

    public Option<bool> RemoveExternalId { get; } = new("--remove-external-id")
    {
        Description = "Clear the existing external id. Takes precedence over --external-id."
    };

    public Option<string?> Color { get; } = new("--color")
    {
        Description = "New color as a hex code, e.g. '#FF0000'. Leaves the existing color unchanged when omitted."
    };

    public Option<bool> RemoveColor { get; } = new("--remove-color")
    {
        Description = "Clear the existing color. Takes precedence over --color."
    };

    public void AddTo(Command command)
    {
        command.Add(Name);

        command.Add(Description);

        command.Add(ShelfLife);

        command.Add(RemoveShelfLife);

        command.Add(UnitValueScore);

        command.Add(RemoveUnitValueScore);

        command.Add(Mass);

        command.Add(RemoveMass);

        command.Add(LengthX);

        command.Add(LengthY);

        command.Add(LengthZ);

        command.Add(RemoveLengthX);

        command.Add(RemoveLengthY);

        command.Add(RemoveLengthZ);

        command.Add(ExternalId);

        command.Add(RemoveExternalId);

        command.Add(Color);

        command.Add(RemoveColor);
    }

    /// <summary>
    /// Throws <see cref="FormatException"/> when a measure option is malformed.
    /// </summary>
    public ArticleUpdateDto Build(ParseResult parseResult)
    {
        var removeShelfLife = parseResult.GetValue(RemoveShelfLife);
        var removeMass = parseResult.GetValue(RemoveMass);
        var removeUnitValueScore = parseResult.GetValue(RemoveUnitValueScore);

        var dto = new ArticleUpdateDto
        {
            Name = parseResult.GetValue(Name),
            Description = parseResult.GetValue(Description),
            ShelfLife = parseResult.GetValue(ShelfLife),
            RemoveShelfLife = removeShelfLife ? true : null,
            UnitValueScore = parseResult.GetValue(UnitValueScore),
            RemoveUnitValueScore = removeUnitValueScore ? true : null,
            RemoveMass = removeMass ? true : null
        };

        var mass = parseResult.GetValue(Mass);
        if (mass is not null)
        {
            dto.Mass = MeasureParser.Measure(mass, "--mass");
        }

        var dimension = BuildDimension(parseResult);
        if (dimension is not null)
        {
            dto.Dimension = dimension;
        }

        var externalId = parseResult.GetValue(ExternalId);
        if (!string.IsNullOrWhiteSpace(externalId))
        {
            dto.ExternalId = externalId;
        }

        if (parseResult.GetValue(RemoveExternalId))
        {
            dto.RemoveExternalId = true;
        }

        var color = parseResult.GetValue(Color);
        if (!string.IsNullOrWhiteSpace(color))
        {
            dto.Color = color;
        }

        if (parseResult.GetValue(RemoveColor))
        {
            dto.RemoveColor = true;
        }

        return dto;
    }

    private ArticleDimensionUpdateDto? BuildDimension(ParseResult parseResult)
    {
        var lengthX = parseResult.GetValue(LengthX);
        var lengthY = parseResult.GetValue(LengthY);
        var lengthZ = parseResult.GetValue(LengthZ);
        var removeX = parseResult.GetValue(RemoveLengthX);
        var removeY = parseResult.GetValue(RemoveLengthY);
        var removeZ = parseResult.GetValue(RemoveLengthZ);

        if (lengthX is null && lengthY is null && lengthZ is null
            && !removeX && !removeY && !removeZ)
        {
            return null;
        }

        var dimension = new ArticleDimensionUpdateDto
        {
            RemoveLengthX = removeX ? true : null,
            RemoveLengthY = removeY ? true : null,
            RemoveLengthZ = removeZ ? true : null
        };

        if (lengthX is not null)
        {
            dimension.LengthX = MeasureParser.Measure(lengthX, "--length-x");
        }

        if (lengthY is not null)
        {
            dimension.LengthY = MeasureParser.Measure(lengthY, "--length-y");
        }

        if (lengthZ is not null)
        {
            dimension.LengthZ = MeasureParser.Measure(lengthZ, "--length-z");
        }

        return dimension;
    }
}
