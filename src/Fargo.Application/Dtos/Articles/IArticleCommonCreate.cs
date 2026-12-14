using Fargo.Core.Informations;
using System.Drawing;
using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <summary>
/// The fields every article-creation request shares, whatever the type. Each create DTO implements it so the common
/// fields are applied in one place.
/// </summary>
public interface IArticleCommonCreate
{
    Name Name { get; }

    Description? Description { get; }

    TimeSpan? ShelfLife { get; }

    UnitValueScore? UnitValueScore { get; }

    Color? Color { get; }

    Mass? Mass { get; }

    ArticleDimensionDto? Dimension { get; }

    ExternalId? ExternalId { get; }

    IReadOnlyCollection<Guid>? PartitionsToAdd { get; }
}
