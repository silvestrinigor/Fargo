using System.Collections.Concurrent;
using Fargo.Client.ErrorHandling;
using Fargo.Web.Authentication;

namespace Fargo.Web.Common;

/// <summary>
/// Reads the display names of entities the user sees only by identifier, such as the partitions of an article, and
/// tells which ones the user cannot see.
/// </summary>
/// <remarks>
/// <para>
/// Scoped, so the outcomes are cached for one circuit: switching between articles does not read the same partition
/// twice. Available and restricted outcomes are cached; a transient failure is not, so the next view tries again. An
/// expired session is not swallowed.
/// </para>
/// <para>
/// Partitions are decided from the user's access first (<see cref="UserAccess"/>), with no request: a partition
/// outside the access set is restricted, and without the permission to read partitions none is read.
/// </para>
/// </remarks>
public sealed class NameResolver(CurrentUserApi api, UserAccessService access)
{
    private const string ArticleKind = "article";
    private const string PartitionKind = "partition";

    private readonly ConcurrentDictionary<(string Kind, Guid Guid), Task<ResolvedName>> names = new();

    /// <summary>
    /// Drops the cached name of an article, for example after it was renamed.
    /// </summary>
    public void ForgetArticle(Guid guid)
        => names.TryRemove((ArticleKind, guid), out _);

    /// <summary>
    /// Drops the cached name of a partition, for example after it was renamed, moved or deleted.
    /// </summary>
    public void ForgetPartition(Guid guid)
        => names.TryRemove((PartitionKind, guid), out _);

    public Task<IReadOnlyDictionary<Guid, ResolvedName>> ArticlesAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
        => ResolveAsync(ArticleKind, guids, async (guid, ct) =>
        {
            var client = await api.GetClientAsync();

            return (await client.V1.Articles[guid].GetAsync(cancellationToken: ct))?.Name;
        }, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, ResolvedName>> PartitionsAsync(
        IEnumerable<Guid> guids, CancellationToken cancellationToken = default)
    {
        var all = guids.Distinct().ToList();
        var user = await access.GetAsync(cancellationToken);

        if (!user.CanReadPartitions)
        {
            return all.ToDictionary(g => g, _ => ResolvedName.NoPermission);
        }

        var result = all
            .Where(g => !user.Partitions.Contains(g))
            .ToDictionary(g => g, _ => ResolvedName.Restricted);

        var readable = await ResolveAsync(PartitionKind, all.Where(user.Partitions.Contains), async (guid, ct) =>
        {
            var client = await api.GetClientAsync();

            return (await client.V1.Partitions[guid].GetAsync(cancellationToken: ct))?.Name;
        }, cancellationToken);

        foreach (var (guid, name) in readable)
        {
            result[guid] = name;
        }

        return result;
    }

    private async Task<IReadOnlyDictionary<Guid, ResolvedName>> ResolveAsync(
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

            ResolvedName name;

            try
            {
                name = await task.WaitAsync(cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                names.TryRemove(KeyValuePair.Create(key, task));

                throw;
            }

            // A transient failure is not cached. Only this lookup is removed, not a newer one.
            if (name.State == ReferenceState.Unavailable)
            {
                names.TryRemove(KeyValuePair.Create(key, task));
            }

            return (guid, name);
        });

        var results = await Task.WhenAll(lookups);

        return results.ToDictionary(r => r.guid, r => r.name);
    }

    private static async Task<ResolvedName> ReadAsync(Guid guid, Func<Guid, CancellationToken, Task<string?>> read)
    {
        try
        {
            return await read(guid, CancellationToken.None) is { } name
                ? ResolvedName.Available(name)
                : ResolvedName.Restricted;
        }
        catch (NotFoundApiException)
        {
            // Hidden or deleted: the API answers both with 404.
            return ResolvedName.Restricted;
        }
        catch (ForbiddenApiException)
        {
            return ResolvedName.NoPermission;
        }
        catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
        {
            return ResolvedName.Unavailable;
        }
    }
}