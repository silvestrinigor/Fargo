namespace Fargo.Core.Entities.Items;

/// <summary>
/// The mass of everything inside a container at any depth, the volume of what is directly inside it, and how old
/// the figures are.
/// </summary>
/// <param name="DirectVolume">
/// The volumes of what is directly inside the container. What is inside a nested container stands in that
/// container, so it adds nothing; the nested container counts as its own volume.
/// </param>
/// <param name="CalculatedAt">
/// When the oldest stored figure behind <paramref name="Mass"/> was calculated. A container whose stored figure is
/// being recalculated is calculated on the spot and counts as now.
/// </param>
public sealed record ContainerContents(ContentsMass Mass, ContentsVolume DirectVolume, DateTimeOffset CalculatedAt);
