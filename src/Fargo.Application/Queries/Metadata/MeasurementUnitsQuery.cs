using Fargo.Application.Abstractions;
using Fargo.Core.Units;

namespace Fargo.Application.Queries.Metadata;

/// <param name="Abbreviation">What the API accepts and returns in a measurement's <c>unit</c>.</param>
public sealed record MeasurementUnitDto(string Abbreviation, string Name);

public enum MeasurementKind
{
    Mass = 1,
    Length = 2,
    Volume = 3,
}

/// <summary>
/// The units a mass, a length or an volume can be given in. Units are abbreviations in the API, so the list has no numeric code.
/// </summary>
public sealed record MeasurementUnitsQuery(MeasurementKind Kind) : IQuery<IReadOnlyList<MeasurementUnitDto>>;

public sealed class MeasurementUnitsQueryHandler : IQueryHandler<MeasurementUnitsQuery, IReadOnlyList<MeasurementUnitDto>>
{
    private static readonly IReadOnlyList<MeasurementUnitDto> mass =
        [.. MeasurementUnits.Mass.Select(u => new MeasurementUnitDto(u.Abbreviation, u.Name))];

    private static readonly IReadOnlyList<MeasurementUnitDto> length =
        [.. MeasurementUnits.Length.Select(u => new MeasurementUnitDto(u.Abbreviation, u.Name))];

    private static readonly IReadOnlyList<MeasurementUnitDto> volume =
        [.. MeasurementUnits.Volume.Select(u => new MeasurementUnitDto(u.Abbreviation, u.Name))];

    public Task<IReadOnlyList<MeasurementUnitDto>> HandleAsync(MeasurementUnitsQuery query, CancellationToken cancellationToken = default)
        => Task.FromResult(query.Kind switch
        {
            MeasurementKind.Mass => mass,
            MeasurementKind.Length => length,
            _ => volume,
        });
}
