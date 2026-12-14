using UnitsNet;

namespace Fargo.Application.Dtos.Stock;

/// <summary>
/// Stock of an event-tracked article entering a container: added, or lost stock found.
/// </summary>
/// <param name="OccurredAt">UTC. <see langword="null"/> makes the server record the current instant.</param>
/// <param name="EnforceMaxMass">
/// Reject the request when the container would exceed its maximum mass (the quantity times the article's mass). Off by
/// default.
/// </param>
/// <param name="EnforceMaxVolume">
/// Reject the request when the container would exceed its maximum volume (the quantity times the article's volume). Off
/// by default.
/// </param>
public sealed record StockIncreaseDto(
    Guid ArticleGuid,
    Guid ItemContainerGuid,
    Scalar Quantity,
    DateTimeOffset? OccurredAt = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false);

/// <summary>
/// Stock of an event-tracked article leaving a container: removed, or lost.
/// </summary>
/// <param name="OccurredAt">UTC. <see langword="null"/> makes the server record the current instant.</param>
public sealed record StockDecreaseDto(
    Guid ArticleGuid,
    Guid ItemContainerGuid,
    Scalar Quantity,
    DateTimeOffset? OccurredAt = null);

/// <param name="OccurredAt">UTC. <see langword="null"/> makes the server record the current instant.</param>
/// <param name="EnforceMaxMass">
/// Reject the request when the destination would exceed its maximum mass. Off by default.
/// </param>
/// <param name="EnforceMaxVolume">
/// Reject the request when the destination would exceed its maximum volume. Off by default.
/// </param>
public sealed record StockMoveDto(
    Guid ArticleGuid,
    Guid FromItemContainerGuid,
    Guid ToItemContainerGuid,
    Scalar Quantity,
    DateTimeOffset? OccurredAt = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false);

/// <summary>
/// Whole kits of an event-tracked kit or pack assembled or disassembled in one container.
/// </summary>
/// <param name="ArticleGuid">The kit or pack.</param>
/// <param name="Quantity">The number of kits.</param>
/// <param name="OccurredAt">UTC. <see langword="null"/> makes the server record the current instant.</param>
/// <param name="EnforceMaxMass">
/// Reject the request when the net mass the operation adds would make the container exceed its maximum mass.
/// </param>
/// <param name="EnforceMaxVolume">
/// Reject the request when the net volume the operation adds would make the container exceed its maximum volume.
/// </param>
public sealed record StockAssemblyDto(
    Guid ArticleGuid,
    Guid ItemContainerGuid,
    Scalar Quantity,
    DateTimeOffset? OccurredAt = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false);
