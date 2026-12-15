namespace Fargo.Web.Common;

/// <summary>
/// An entity shown by name.
/// </summary>
/// <param name="Name"><see langword="null"/> while the name is still being read.</param>
public sealed record NamedReference(Guid Guid, string? Name);