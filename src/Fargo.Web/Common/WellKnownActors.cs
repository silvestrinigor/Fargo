namespace Fargo.Web.Common;

/// <summary>
/// Actor identifiers that are fixed by the server contract, so the web app can recognize them without a lookup.
/// </summary>
public static class WellKnownActors
{
    /// <summary>
    /// The built-in System actor, which native Fargo services act as. It is neither a user nor a service account, so
    /// it is not found by those lookups; it is shown by its own name instead. Mirrors
    /// <c>Fargo.Core.Common.FargoCoreWellKnowGuids.SystemActorGuid</c>.
    /// </summary>
    public static readonly Guid System = new("00000000-0000-0000-0000-000000000005");
}
