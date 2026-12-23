using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;
using Fargo.Web.Common;

namespace Fargo.Web.Partitions;

/// <summary>
/// Reads and changes partitions for the signed-in user and hides the generated client types from the components.
/// </summary>
/// <remarks>
/// API errors propagate as <see cref="FargoApiException"/>. After a change it clears what the web app keeps about
/// partitions: the cached names, and the user's access, which lists the partitions the user can reach.
/// </remarks>
public sealed class PartitionService(CurrentUserApi api, NameResolver nameResolver, UserAccessService access)
{
    /// <summary>One page of a partition's history, newest first.</summary>
    public async Task<HistoryPage> GetHistoryAsync(
        Guid partitionGuid, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.PartitionEvents.GetAsync(request =>
        {
            request.QueryParameters.PartitionGuid = partitionGuid;
            request.QueryParameters.Sort = "-occurredat";
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var entries = (result?.Items ?? [])
            .Where(e => e.Guid.HasValue)
            .Select(e => new HistoryEntry(e.Guid!.Value, e.EventType ?? 0, e.OccurredAt, e.ActorGuid))
            .ToList();

        return new HistoryPage(entries, result?.TotalCount ?? entries.Count, result?.HasNextPage ?? false);
    }

    /// <summary>The largest page the API returns.</summary>
    public const int PageSize = 1000;

    /// <summary>
    /// Every partition the user can see, read page by page.
    /// </summary>
    public async Task<IReadOnlyList<PartitionItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var result = new List<PartitionItem>();

        for (var page = 1; ; page++)
        {
            var current = page;

            var response = await client.V1.Partitions.GetAsync(request =>
            {
                request.QueryParameters.Page = current;
                request.QueryParameters.Limit = PageSize;
            }, cancellationToken);

            result.AddRange((response?.Items ?? []).Select(ToItem).OfType<PartitionItem>());

            if (response?.HasNextPage != true)
            {
                return result;
            }
        }
    }

    /// <returns><see langword="null"/> when the partition does not exist or the user cannot see it.</returns>
    public async Task<PartitionItem?> GetAsync(Guid partitionGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        try
        {
            return ToItem(await client.V1.Partitions[partitionGuid].GetAsync(cancellationToken: cancellationToken));
        }
        catch (NotFoundApiException)
        {
            return null;
        }
    }

    public async Task<Guid> CreateAsync(PartitionCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var guid = await client.V1.Partitions.PostAsync(
            new PartitionCreateDto
            {
                Name = model.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                ParentPartitionGuid = model.ParentGuid
            },
            cancellationToken: cancellationToken);

        // The new partition is below one the user can reach, but the cached access does not list it yet.
        await access.InvalidateAsync();

        return guid ?? throw new InvalidOperationException("The API created the partition without returning its identifier.");
    }

    /// <summary>
    /// Sends the name and description first, then the parent, and stops at the first part the API refuses.
    /// </summary>
    public async Task<PartitionSaveResult> SaveAsync(
        Guid partitionGuid, PartitionChanges changes, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();
        var partition = client.V1.Partitions[partitionGuid];

        var steps = new List<(PartitionSavePart Part, Func<Task> Send)>();

        if (changes.Fields is { } fields)
        {
            steps.Add((PartitionSavePart.Fields, () => partition.PatchAsync(fields, cancellationToken: cancellationToken)));
        }

        if (changes.NewParentGuid is { } parent)
        {
            steps.Add((PartitionSavePart.Parent, () => partition.Parent.PutAsync(
                new ParentPartitionDto { ParentPartitionGuid = parent }, cancellationToken: cancellationToken)));
        }

        var saved = new List<PartitionSavePart>();

        try
        {
            foreach (var (part, send) in steps)
            {
                try
                {
                    await send();
                }
                catch (Exception ex) when (ex is HttpRequestException or FargoApiException and not UnauthorizedApiException)
                {
                    return new PartitionSaveResult(saved, part, ex);
                }

                saved.Add(part);
            }

            return new PartitionSaveResult(saved, null, null);
        }
        finally
        {
            await ForgetAsync(partitionGuid, saved.Contains(PartitionSavePart.Parent));
        }
    }

    /// <summary>
    /// Moves a partition under a new parent (<c>PUT .../parent</c>). The subtree moves with it, so the partitions the
    /// user can reach change: the cached access is cleared.
    /// </summary>
    public async Task MoveAsync(Guid partitionGuid, Guid newParentGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Partitions[partitionGuid].Parent.PutAsync(
            new ParentPartitionDto { ParentPartitionGuid = newParentGuid }, cancellationToken: cancellationToken);

        await ForgetAsync(partitionGuid, accessChanged: true);
    }

    /// <summary>
    /// Partitions whose name or description matches <paramref name="search"/>, first page only, for a picker.
    /// </summary>
    public async Task<IReadOnlyList<NamedReference>> SearchAsync(
        string? search, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.Partitions.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
            request.QueryParameters.Page = 1;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        return (result?.Items ?? [])
            .Where(p => p.Guid.HasValue)
            .Select(p => p.Name is { } name
                ? new NamedReference(p.Guid!.Value, name)
                : new NamedReference(p.Guid!.Value, null, ReferenceState.Unavailable))
            .ToList();
    }

    public async Task DeleteAsync(Guid partitionGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.Partitions[partitionGuid].DeleteAsync(cancellationToken: cancellationToken);

        await ForgetAsync(partitionGuid, accessChanged: true);
    }

    private async Task ForgetAsync(Guid partitionGuid, bool accessChanged)
    {
        nameResolver.ForgetPartition(partitionGuid);

        if (accessChanged)
        {
            await access.InvalidateAsync();
        }
    }

    private static PartitionItem? ToItem(PartitionDto? dto)
        => dto?.Guid is { } guid
            ? new PartitionItem(
                guid,
                dto.Name ?? string.Empty,
                string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description,
                dto.ParentPartitionGuid,
                dto.IsGlobalPartition ?? dto.ParentPartitionGuid is null)
            : null;
}
