using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// <see langword="null"/> leaves a value unchanged. The <c>Remove*</c> flags clear the value and take
/// precedence over the matching new value.
/// </summary>
public sealed record ArticleUpdateDto(
    Name? Name = null,
    Description? Description = null,
    TimeSpan? ShelfLife = null,
    bool RemoveShelfLife = false,
    UnitValueScore? UnitValueScore = null,
    bool RemoveUnitValueScore = false,
    Mass? Mass = null,
    bool RemoveMass = false,
    ArticleDimensionUpdateDto? Dimension = null,
    ExternalId? ExternalId = null,
    bool RemoveExternalId = false,
    Color? Color = null,
    bool RemoveColor = false
);
