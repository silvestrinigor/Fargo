namespace Fargo.Application.Dtos.Items;

/// <param name="IsFixed">
/// <see langword="true"/> to fix the item in place, <see langword="false"/> to release it. Asking for the state the
/// item already has does nothing.
/// </param>
public sealed record ItemSetFixedDto(
    bool IsFixed
);
