using Fargo.Core.Informations;

namespace Fargo.Application.Dtos.Items;

/// <summary>
/// Changes the item's own name and note. <see langword="null"/> leaves a value unchanged; an empty value clears it.
/// </summary>
/// <param name="Name">The new name, or an empty string to clear it. <see langword="null"/> leaves it unchanged.</param>
/// <param name="Description">The new note, or an empty note to clear it. <see langword="null"/> leaves it unchanged.</param>
public sealed record ItemUpdateDto(
    string? Name = null,
    Description? Description = null
);
