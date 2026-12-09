namespace Fargo.Application.Dtos.Items;

/// <param name="IsLost">
/// <see langword="true"/> to mark the item lost, <see langword="false"/> to mark it found. Asking for the state the item
/// already has does nothing.
/// </param>
public sealed record ItemSetLostDto(
    bool IsLost
);
