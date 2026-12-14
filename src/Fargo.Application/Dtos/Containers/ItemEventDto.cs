using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Containers;

/// <param name="ItemGuid">The item the event is about. For a stock event, the container whose stock changed.</param>
/// <param name="ActorGuid">
/// The actor that caused the event. Capacity, expiry and opening balance events are recorded by the maintenance
/// service, so it is the system actor; the other events are caused by the actor that changed the item or the stock.
/// The guid is not a link: it may name an actor that no longer exists.
/// </param>
/// <param name="FromItemContainerGuid">
/// The container the item left, for a moved, lost or consumed event of the item. <see langword="null"/> when it was
/// loose, and for the other types, stock events included. Not a link: the container may be deleted.
/// </param>
/// <param name="ToItemContainerGuid">
/// The container the item entered, for a created, moved, found or restored event of the item. <see langword="null"/> when
/// it is loose, and for the other types, stock events included. Not a link: the container may be deleted.
/// </param>
/// <param name="PreviousBand"><see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.</param>
/// <param name="NewBand"><see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.</param>
/// <param name="UsedMass">
/// The mass inside the container, nested containers included, when the event was recorded. In the unit of
/// <paramref name="MaxMass"/>. <see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.
/// </param>
/// <param name="MaxMass">
/// The maximum mass of the container when the event was recorded. <see langword="null"/> unless the type is
/// <see cref="ItemEventType.CapacityChanged"/>.
/// </param>
/// <param name="ArticleGuid">For a stock event, the article whose stock changed. <see langword="null"/> otherwise.</param>
/// <param name="Quantity">
/// For a stock event, the quantity, always positive; 1 for an entity item. <see langword="null"/> otherwise.
/// </param>
/// <param name="StockEffect">
/// For a stock event, whether it increased or decreased the own stock of the container, nested containers not
/// included. <see langword="null"/> otherwise.
/// </param>
/// <param name="CorrelationGuid">
/// Joins the events of one operation: the two halves of a stock move, the events of a kit assembly, or an item's event
/// and the stock events of its containers. <see langword="null"/> when the event stands alone.
/// </param>
public sealed record ItemEventDto(
    Guid Guid,
    Guid ItemGuid,
    Guid ActorGuid,
    ItemEventType EventType,
    DateTimeOffset OccurredAt,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid,
    CapacityBand? PreviousBand,
    CapacityBand? NewBand,
    Mass? UsedMass,
    Mass? MaxMass,
    Guid? ArticleGuid,
    Scalar? Quantity,
    StockEffect? StockEffect,
    Guid? CorrelationGuid
);

public static class ItemEventDtoMapping
{
    public static ItemEventDto ToDto(this ItemEvent itemEvent)
    {
        ArgumentNullException.ThrowIfNull(itemEvent);

        return new(
            itemEvent.Guid,
            itemEvent.ItemGuid,
            itemEvent.ActorGuid,
            itemEvent.ItemEventType,
            itemEvent.OccurredAt,
            itemEvent.FromItemContainerGuid,
            itemEvent.ToItemContainerGuid,
            itemEvent.PreviousBand,
            itemEvent.NewBand,
            itemEvent.UsedMass,
            itemEvent.MaxMass,
            itemEvent.ArticleGuid,
            itemEvent.Quantity,
            itemEvent.StockEffect,
            itemEvent.CorrelationGuid);
    }
}
