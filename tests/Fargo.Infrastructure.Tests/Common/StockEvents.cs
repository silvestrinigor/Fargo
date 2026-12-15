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
    public static StockEvent[] Added(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [StockEvent.NewStockAddedEvent(article, container, quantity, at, actor)];

    public static StockEvent[] Removed(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [StockEvent.NewStockRemovedEvent(article, container, quantity, at, actor)];

    public static StockEvent[] Lost(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [StockEvent.NewStockLostEvent(article, container, quantity, at, actor)];

    public static StockEvent[] Found(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [StockEvent.NewStockFoundEvent(article, container, quantity, at, actor)];

    public static StockEvent[] Consumed(Article article, Item container, Scalar quantity, DateTimeOffset at, Guid actor)
        => [StockEvent.NewStockConsumedEvent(article, container, quantity, Guid.NewGuid(), at, actor)];

    public static StockEvent[] Moved(Article article, Item from, Item to, Scalar quantity, DateTimeOffset at, Guid actor)
    {
        var (origin, destination) = StockEvent.NewStockMovedEvents(article, from, to, quantity, at, actor);

        return [origin, destination];
    }

    public static StockEvent[] All(params StockEvent[][] events) => [.. events.SelectMany(e => e)];
}
