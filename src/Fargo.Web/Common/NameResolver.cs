using System.Collections.Concurrent;
using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;

namespace Fargo.Web.Common;

/// <summary>
/// Reads the display names of entities the user sees only by identifier, such as the partitions of an article.
/// </summary>
/// <remarks>
/// Scoped, so the names are cached for one circuit: switching between articles does not read the same partition
/// twice. A name that cannot be read (no permission, deleted, server error) is left out of the result, and the caller
/// shows the identifier instead. An expired session is not swallowed.
/// </remarks>
public sealed class NameResolver(CurrentUserApi api)
{
    private readonly ConcurrentDictionary<(string Kind, Guid Guid), Task<string?>> names = new();

    /// <summary>
    /// Drops the cached name of an article, for example after it was renamed.
    /// </summary>
    public void ForgetArticle(Guid guid)
        => names.TryRemove(("article", guid), out _);

    public Task<IReadOnlyDictionary<Guid, string>> ArticlesAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync("article", guids, async (guid, ct) =>
        {
            var client = await api.GetClientAsync();

            return (await client.V1.Articles[guid].GetAsync(cancellationToken: ct))?.Name;
        }, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, string>> PartitionsAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync("partition", guids, async (guid, ct) =>
        {
            var client = await api.GetClientAsync();

            return (await client.V1.Partitions[guid].GetAsync(cancellationToken: ct))?.Name;
        }, cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, string>> ResolveAsync(
        string kind,
        IEnumerable<Guid> guids,
        Func<Guid, CancellationToken, Task<string?>> read,
        CancellationToken cancellationToken)
    {
        var lookups = guids.Distinct().Select(async guid =>
        {
            // Not tied to the caller's token: a cached lookup must not fail for the next caller because the first
            // one moved on to another article.
            var key = (kind, guid);

            var task = names.GetOrAdd(key, _ => ReadAsync(guid, read));

            string? name;

            try
            {
                name = await task.WaitAsync(cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                names.TryRemove(KeyValuePair.Create(key, task));

                throw;
            }

            // Do not cache a failure: the next view tries again. Only this lookup is removed, not a newer one.
            if (name is null)
            {
                names.TryRemove(KeyValuePair.Create(key, task));
            }

            return (guid, name);
        });

        var results = await Task.WhenAll(lookups);

        return results
            .Where(r => r.name is not null)
            .ToDictionary(r => r.guid, r => r.name!);
    }

    private static async Task<string?> ReadAsync(Guid guid, Func<Guid, CancellationToken, Task<string?>> read)
    {
        try
        {
            return await read(guid, CancellationToken.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
        {
            return null;
        }
    }
}