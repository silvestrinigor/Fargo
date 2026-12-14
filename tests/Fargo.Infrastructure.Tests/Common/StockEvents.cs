using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Common;

/// <summary>
/// The stock events of event-tracked articles, as the stock commands record them, for seeding tests.
/// </summary>
internal static class StockEvents
{
    public static ItemEvent[] Added(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [ItemEvent.NewStockAddedEvent(article, container, quantity, at, actor)];

    public static ItemEvent[] Removed(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [ItemEvent.NewStockRemovedEvent(article, container, quantity, at, actor)];

    public static ItemEvent[] Lost(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [ItemEvent.NewStockLostEvent(article, container, quantity, at, actor)];

    public static ItemEvent[] Found(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [ItemEvent.NewStockFoundEvent(article, container, quantity, at, actor)];

    public static ItemEvent[] Consumed(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [ItemEvent.NewStockConsumedEvent(article, container, quantity, Guid.NewGuid(), at, actor)];

    public static ItemEvent[] Moved(Article article, Item from, Item to, Scalar quantity, DateTimeOffset at, Guid actor)
    {
        var (origin, destination) = ItemEvent.NewStockMovedEvents(article, from, to, quantity, at, actor);

        return [origin, destination];
    }

    public static ItemEvent[] All(params ItemEvent[][] events) => [.. events.SelectMany(e => e)];
}
