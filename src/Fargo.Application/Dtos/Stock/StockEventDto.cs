using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Stock;

/// <param name="ContainerGuid">The container whose own stock changed.</param>
/// <param name="ArticleGuid">The stocked article.</param>
/// <param name="ActorGuid">
/// The actor that caused the event. An opening balance is recorded by the maintenance service, so it is the system
/// actor. The guid is not a link: it may name an actor that no longer exists.
/// </param>
/// <param name="Quantity">The quantity, always positive; 1 for an entity item.</param>
/// <param name="StockEffect">
/// Whether it increased or decreased the own stock of the container, nested containers not included.
/// </param>
/// <param name="CorrelationGuid">
/// Joins the events of one operation: the two halves of a stock move, the events of a kit assembly, or an item's event
/// and the stock events of its containers. <see langword="null"/> when the event stands alone.
/// </param>
public sealed record StockEventDto(
    Guid Guid,
    Guid ContainerGuid,
    Guid ArticleGuid,
    Guid ActorGuid,
    StockEventType EventType,
    DateTimeOffset OccurredAt,
    Scalar Quantity,
    StockEffect StockEffect,
    Guid? CorrelationGuid
);

public static class StockEventDtoMapping
{
    public static StockEventDto ToDto(this StockEvent stockEvent)
    {
        ArgumentNullException.ThrowIfNull(stockEvent);

        return new(
            stockEvent.Guid,
            stockEvent.ContainerGuid,
            stockEvent.ArticleGuid,
            stockEvent.ActorGuid,
            stockEvent.StockEventType,
            stockEvent.OccurredAt,
            stockEvent.Quantity,
            stockEvent.StockEffect,
            stockEvent.CorrelationGuid);
    }
}
