namespace Fargo.Application.Dtos.Articles;

/// <param name="Active">
/// The active stock: a whole number of items for entity-tracked articles, or the net of movement events (received
/// minus dispatched) for event-tracked articles, which may be fractional. Lost items and items inside a lost
/// container are not counted.
/// </param>
public sealed record ArticleInventoryDto(
    double Active
);
