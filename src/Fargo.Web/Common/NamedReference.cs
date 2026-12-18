namespace Fargo.Web.Common;

/// <summary>
/// How far the web app got in reading a referenced entity.
/// </summary>
public enum ReferenceState
{
    /// <summary>The name is being read.</summary>
    Loading,

    /// <summary>The name was read.</summary>
    Available,

    /// <summary>
    /// The user cannot see the entity: it is in a partition the user has no access to, or it no longer exists. The
    /// API answers both the same way, on purpose, so they are not told apart.
    /// </summary>
    Restricted,

    /// <summary>The user lacks the permission to read this kind of entity at all.</summary>
    NoPermission,

    /// <summary>The name could not be read this time, for example a server error. Not cached: the next view tries again.</summary>
    Unavailable
}

/// <summary>
/// An entity shown by name.
/// </summary>
/// <param name="Name">Set when <paramref name="State"/> is <see cref="ReferenceState.Available"/>.</param>
public sealed record NamedReference(Guid Guid, string? Name, ReferenceState State)
{
    /// <summary>A reference whose name is known, or still to be read when <paramref name="name"/> is <see langword="null"/>.</summary>
    public NamedReference(Guid guid, string? name)
        : this(guid, name, name is null ? ReferenceState.Loading : ReferenceState.Available)
    {
    }
}

/// <summary>
/// The outcome of reading the name of one entity.
/// </summary>
public sealed record ResolvedName(ReferenceState State, string? Name = null)
{
    public static readonly ResolvedName Restricted = new(ReferenceState.Restricted);

    public static readonly ResolvedName NoPermission = new(ReferenceState.NoPermission);

    public static readonly ResolvedName Unavailable = new(ReferenceState.Unavailable);

    public static ResolvedName Available(string name) => new(ReferenceState.Available, name);
}
