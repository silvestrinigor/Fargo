namespace Fargo.Core.Entities.Items;

/// <summary>
/// The mass of everything inside a container at any depth, and how old the figure is.
/// </summary>
/// <param name="CalculatedAt">
/// When the oldest stored figure behind <paramref name="Mass"/> was calculated. A container whose stored figure is
/// being recalculated is calculated on the spot and counts as now.
/// </param>
public sealed record ContainerContents(ContentsMass Mass, DateTimeOffset CalculatedAt);
