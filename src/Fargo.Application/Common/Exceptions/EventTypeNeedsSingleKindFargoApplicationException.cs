using Fargo.Core.Common;

namespace Fargo.Application.Common.Exceptions;

/// <summary>
/// A cross-kind events query filtered by an event type without narrowing to one kind. The type numbers mean
/// different things per kind, so the filter needs exactly one. Surfaced as 400 Bad Request.
/// </summary>
public sealed class EventTypeNeedsSingleKindFargoApplicationException()
    : FargoApplicationException(
        FargoErrorCodes.RequestEventTypeNeedsSingleKind,
        "The event type filter can only be used with exactly one event kind.",
        FargoErrorType.InvalidOperation);
