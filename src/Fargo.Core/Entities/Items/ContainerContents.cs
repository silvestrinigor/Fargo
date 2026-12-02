namespace Fargo.Core.Entities.Items;

/// <summary>
/// The mass of everything inside a container at any depth, the floor space of what is directly inside it, and how old
/// the figures are.
/// </summary>
/// <param name="DirectArea">
/// The footprints of what is directly inside the container. What is inside a nested container stands in that
/// container, so it takes no floor space of its own.
/// </param>
/// <param name="CalculatedAt">
/// When the oldest stored figure behind <paramref name="Mass"/> was calculated. A container whose stored figure is
/// being recalculated is calculated on the spot and counts as now.
/// </param>
public sealed record ContainerContents(ContentsMass Mass, ContentsArea DirectArea, DateTimeOffset CalculatedAt);
