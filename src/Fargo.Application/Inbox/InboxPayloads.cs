namespace Fargo.Application.Inbox;

/// <summary>
/// The payload of the <c>ArticleItemEvent*</c> messages. Which containers are required depends on the message type, as for
/// <c>POST /v1/articles/{guid}/events</c>: created and found need <see cref="ItemContainerGuid"/> as the destination,
/// deleted and lost need it as the origin, and moved needs <see cref="FromItemContainerGuid"/> and
/// <see cref="ToItemContainerGuid"/>.
/// </summary>
/// <param name="Quantity">A plain number of units.</param>
/// <param name="OccurredAt">UTC. <see langword="null"/> makes the worker record the instant it applies the message.</param>
public sealed record InboxStockEventPayload(
    Guid ArticleGuid,
    double Quantity,
    Guid? ItemContainerGuid = null,
    Guid? FromItemContainerGuid = null,
    Guid? ToItemContainerGuid = null,
    DateTimeOffset? OccurredAt = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false);

public sealed record InboxItemLostPayload(Guid ItemGuid);

/// <param name="ParentItemContainerGuid">Where the item is put; <see langword="null"/> uses the container it was lost from.</param>
public sealed record InboxItemFoundPayload(
    Guid ItemGuid,
    Guid? ParentItemContainerGuid = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false);
