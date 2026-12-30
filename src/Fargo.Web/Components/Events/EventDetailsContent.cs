using Fargo.Web.Events;
using Microsoft.AspNetCore.Components;

namespace Fargo.Web.Components.Events;

/// <summary>
/// The data shown in the event details dialog: the event row already resolved by the list, and the callback that
/// opens the events of the same operation (so the dialog can close before the list re-queries).
/// </summary>
public sealed record EventDetailsContent(EventRow Row, EventCallback<Guid> OnRelated);
