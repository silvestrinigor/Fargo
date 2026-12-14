using UnitsNet;

namespace Fargo.Application.Dtos.Articles;

/// <param name="Active">
/// The active stock: a whole number of items for entity-tracked articles, or the net of movement events (received
/// minus dispatched) for event-tracked articles, which may be fractional. Lost items and items inside a lost
/// container are not counted.
/// </param>
/// <param name="Lost">
/// The stock that counts as lost, in the same unit as <paramref name="Active"/>. For an entity-tracked article, the
/// items with their own lost status plus the active items inside a lost container below the queried scope. For an
/// event-tracked article, the lost balance (lost minus found quantities) plus the net stock inside lost containers
/// below the scope. The queried container itself, and what is above it, is never considered lost. Consumed items are
/// in neither figure.
/// </param>
/// <param name="ActiveMass">
/// <paramref name="Active"/> times the mass of the article. <see langword="null"/> when the article has no mass.
/// </param>
/// <param name="LostMass"><see langword="null"/> when the article has no mass.</param>
/// <param name="ActiveVolume">
/// <paramref name="Active"/> times the volume of the article (its three dimensions multiplied). <see langword="null"/>
/// when the article has no volume. Stock is not stacked, so this is the volume the stock occupies on its own.
/// </param>
/// <param name="LostVolume"><see langword="null"/> when the article has no volume.</param>
public sealed record ArticleInventoryDto(
    double Active,
    double Lost,
    Mass? ActiveMass = null,
    Mass? LostMass = null,
    Volume? ActiveVolume = null,
    Volume? LostVolume = null
);
