using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;
using System.Collections.Concurrent;

namespace Fargo.Web.Common;

/// <summary>
/// Reads the display names of entities the user sees only by identifier, such as the partitions of an article, and
/// tells which ones the user cannot see.
/// </summary>
/// <remarks>
/// <para>
/// Scoped, so the outcomes are cached for one circuit: switching between articles does not read the same name twice.
/// Names come from one kind-independent endpoint, <c>GET /entities/by-guids</c>, which returns the name of every
/// entity the user can access, of any kind, and leaves the rest out, in batches rather than one request per id.
/// </para>
/// <para>
/// An entity the endpoint returns is available; one it leaves out is <see cref="ReferenceState.Restricted"/> —
/// hidden, deleted or out of the user's access, which are not told apart on purpose. A request that fails is not
/// cached, so the next view tries again. An expired session is not swallowed.
/// </para>
/// </remarks>
public sealed class NameResolver(CurrentUserApi api)
{
    /// <summary>The most identifiers sent in one request.</summary>
    private const int BatchSize = 100;

    private readonly ConcurrentDictionary<Guid, ResolvedName> names = new();

    /// <summary>Drops a cached name, for example after the entity was renamed, moved or deleted.</summary>
    public void ForgetArticle(Guid guid) => names.TryRemove(guid, out _);

    public void ForgetPartition(Guid guid) => names.TryRemove(guid, out _);

    public void ForgetUser(Guid guid) => names.TryRemove(guid, out _);

    public void ForgetUserGroup(Guid guid) => names.TryRemove(guid, out _);

    /// <summary>
    /// The names of the actors that caused events: a user by its nameid or a service account by its client id. The
    /// system actor matches nothing and stays restricted.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, ResolvedName>> ActorsAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(guids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, ResolvedName>> UsersAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(guids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, ResolvedName>> UserGroupsAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(guids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, ResolvedName>> ArticlesAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(guids, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, ResolvedName>> PartitionsAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(guids, cancellationToken);

    /// <summary>
    /// The names of entities of mixed kinds, such as the subjects of a cross-kind event list. The kind-independent
    /// endpoint resolves every kind the same way, so the caller does not need to know each entity's kind.
    /// </summary>
    public Task<IReadOnlyDictionary<Guid, ResolvedName>> EntitiesAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(guids, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, ResolvedName>> ResolveAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, ResolvedName>();
        var missing = new List<Guid>();

        foreach (var guid in guids.Distinct())
        {
            if (names.TryGetValue(guid, out var known))
            {
                result[guid] = known;
            }
            else
            {
                missing.Add(guid);
            }
        }

        if (missing.Count == 0)
        {
            return result;
        }

        var client = await api.GetClientAsync();

        foreach (var batch in missing.Chunk(BatchSize))
        {
            try
            {
                var page = await client.V1.Entities.ByGuids.GetAsync(request =>
                {
                    request.QueryParameters.Guids = [.. batch.Select(g => (Guid?)g)];
                    request.QueryParameters.Page = 1;
                    request.QueryParameters.Limit = batch.Length;
                }, cancellationToken);

                var found = (page?.Items ?? [])
                    .Where(e => e.Guid.HasValue && !string.IsNullOrWhiteSpace(e.Name))
                    .ToDictionary(e => e.Guid!.Value, e => e.Name!);

                foreach (var guid in batch)
                {
                    // Returned means available; left out means restricted. Both outcomes are cached.
                    var resolved = found.TryGetValue(guid, out var name)
                        ? ResolvedName.Available(name)
                        : ResolvedName.Restricted;

                    names[guid] = resolved;
                    result[guid] = resolved;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
            {
                // A failed request is not cached, so the next view tries again; shown restricted until then.
                foreach (var guid in batch)
                {
                    result[guid] = ResolvedName.Restricted;
                }
            }
        }

        return result;
    }
}
