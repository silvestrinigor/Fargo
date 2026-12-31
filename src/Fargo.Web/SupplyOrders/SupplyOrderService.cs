using Fargo.Client.ErrorHandling;
using Fargo.Client.Models;
using Fargo.Web.Authentication;
using Fargo.Web.Common;
using System.Globalization;

namespace Fargo.Web.SupplyOrders;

/// <summary>
/// Reads and changes supply orders for the signed-in user and hides the generated client types from the components.
/// </summary>
/// <remarks>
/// API errors propagate as <see cref="FargoApiException"/>. Quantities travel as the client <see cref="Scalar"/>
/// type, which carries either a number or a "value unit" string; this service turns them into plain doubles.
/// </remarks>
public sealed class SupplyOrderService(CurrentUserApi api, NameResolver nameResolver)
{
    public async Task<SupplyOrderPage> GetPageAsync(
        SupplyOrderQuery query, int page, int limit, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var result = await client.V1.SupplyOrders.GetAsync(request =>
        {
            request.QueryParameters.Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
            request.QueryParameters.Status = query.Status;
            request.QueryParameters.Page = page;
            request.QueryParameters.Limit = limit;
        }, cancellationToken);

        var items = (result?.Items ?? [])
            .Where(o => o.Guid.HasValue)
            .Select(o => new SupplyOrderListItem(
                o.Guid!.Value,
                o.Reference ?? string.Empty,
                string.IsNullOrWhiteSpace(o.Description) ? null : o.Description,
                o.Status ?? SupplyOrderStatuses.Draft,
                o.CreatedAt ?? default,
                o.PlacedAt,
                o.ReceivingContainerGuid))
            .ToList();

        return new SupplyOrderPage(items, result?.TotalCount ?? items.Count, result?.HasNextPage ?? false);
    }

    /// <returns><see langword="null"/> when the order does not exist or the user cannot see it.</returns>
    public async Task<SupplyOrderDetails?> GetAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        try
        {
            return ToDetails(await client.V1.SupplyOrders[guid].GetAsync(cancellationToken: cancellationToken));
        }
        catch (NotFoundApiException)
        {
            return null;
        }
    }

    /// <returns><see langword="null"/> when the order does not exist or the user cannot see it.</returns>
    public async Task<IReadOnlyList<SupplyOrderReceiptView>?> GetReceiptsAsync(
        Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        try
        {
            var receipts = await client.V1.SupplyOrders[guid].Receipts.GetAsync(cancellationToken: cancellationToken) ?? [];

            return receipts
                .Where(r => r.Guid.HasValue)
                .Select(r => new SupplyOrderReceiptView(
                    r.Guid!.Value,
                    r.ReceivedAt ?? default,
                    r.ActorGuid ?? Guid.Empty,
                    r.ReceivingContainerGuid ?? Guid.Empty,
                    r.CorrelationGuid ?? Guid.Empty,
                    (r.Lines ?? [])
                        .Where(l => l.ArticleGuid.HasValue)
                        .Select(l => new SupplyOrderReceiptLineView(
                            l.ArticleGuid!.Value,
                            Amount(l.Quantity),
                            (l.CreatedItemGuids ?? []).Where(g => g.HasValue).Select(g => g!.Value).ToList()))
                        .ToList()))
                .ToList();
        }
        catch (NotFoundApiException)
        {
            return null;
        }
    }

    public async Task<Guid> CreateAsync(SupplyOrderCreateModel model, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        var guid = await client.V1.SupplyOrders.PostAsync(
            new SupplyOrderCreateDto
            {
                Reference = model.Reference?.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description,
                ReceivingContainerGuid = model.ReceivingContainer?.Guid,
                Lines = model.Lines.Count == 0
                    ? null
                    : model.Lines
                        .Select(l => new SupplyOrderLineCreateDto { ArticleGuid = l.ArticleGuid, OrderedQuantity = new Scalar { Double = l.Quantity } })
                        .ToList(),
                PartitionsToAdd = model.Partitions.Select(p => (Guid?)p.Guid).ToList()
            },
            cancellationToken: cancellationToken);

        return guid ?? throw new InvalidOperationException("The API created the supply order without returning its identifier.");
    }

    public async Task AddLineAsync(Guid guid, Guid articleGuid, double orderedQuantity, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Lines[articleGuid].PostAsync(
            new SupplyOrderLineQuantityRequest { OrderedQuantity = new Scalar { Double = orderedQuantity } },
            cancellationToken: cancellationToken);
    }

    public async Task ChangeLineAsync(Guid guid, Guid articleGuid, double orderedQuantity, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Lines[articleGuid].PatchAsync(
            new SupplyOrderLineQuantityRequest { OrderedQuantity = new Scalar { Double = orderedQuantity } },
            cancellationToken: cancellationToken);
    }

    public async Task RemoveLineAsync(Guid guid, Guid articleGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Lines[articleGuid].DeleteAsync(cancellationToken: cancellationToken);
    }

    public async Task SetReceivingContainerAsync(Guid guid, Guid? containerGuid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].ReceivingContainer.PutAsync(
            new SupplyOrderReceivingContainerRequest { ReceivingContainerGuid = containerGuid },
            cancellationToken: cancellationToken);
    }

    public async Task PlaceAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Place.PostAsync(cancellationToken: cancellationToken);
    }

    public async Task CancelAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Cancel.PostAsync(cancellationToken: cancellationToken);
    }

    public async Task CloseAsync(Guid guid, CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Close.PostAsync(cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Receives the given quantities into the order's container. <paramref name="idempotencyKey"/> makes the request
    /// safe to retry: the same key is counted once.
    /// </summary>
    public async Task ReceiveAsync(
        Guid guid,
        IReadOnlyCollection<(Guid ArticleGuid, double Quantity)> lines,
        bool enforceMaxMass,
        bool enforceMaxVolume,
        Guid idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var client = await api.GetClientAsync();

        await client.V1.SupplyOrders[guid].Receive.PostAsync(
            new SupplyOrderReceiveDto
            {
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
                Lines = lines
                    .Select(l => new SupplyOrderReceiveLineDto { ArticleGuid = l.ArticleGuid, Quantity = new Scalar { Double = l.Quantity } })
                    .ToList()
            },
            request => request.Headers.Add("Idempotency-Key", idempotencyKey.ToString()),
            cancellationToken);
    }

    /// <summary>A copy of <paramref name="order"/> with the names of its partitions resolved.</summary>
    public async Task<SupplyOrderDetails> ResolvePartitionNamesAsync(SupplyOrderDetails order, CancellationToken cancellationToken = default)
    {
        var names = await nameResolver.PartitionsAsync(order.Partitions.Select(p => p.Guid), cancellationToken);

        return order with
        {
            Partitions = order.Partitions
                .Select(p => names.GetValueOrDefault(p.Guid) is { } name
                    ? p with { Name = name.Name, State = name.State }
                    : p with { State = ReferenceState.Unavailable })
                .ToList()
        };
    }

    private static SupplyOrderDetails? ToDetails(SupplyOrderDto? dto)
        => dto is { Guid: { } guid }
            ? new SupplyOrderDetails(
                guid,
                dto.Reference ?? string.Empty,
                string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description,
                dto.Status ?? SupplyOrderStatuses.Draft,
                dto.CreatedAt ?? default,
                dto.PlacedAt,
                dto.ReceivingContainerGuid,
                (dto.Partitions ?? []).Where(p => p.HasValue).Select(p => new NamedReference(p!.Value, null)).ToList(),
                (dto.Lines ?? [])
                    .Where(l => l.ArticleGuid.HasValue)
                    .Select(l => new SupplyOrderLineView(
                        l.ArticleGuid!.Value,
                        Amount(l.OrderedQuantity),
                        Amount(l.ReceivedQuantity),
                        Amount(l.OutstandingQuantity),
                        l.IsFullyReceived ?? false,
                        l.IsOverReceived ?? false))
                    .ToList())
            : null;

    // A Scalar carries either a bare number or a "value unit" string; read whichever is present.
    private static double Amount(Scalar? scalar)
    {
        if (scalar is null)
        {
            return 0;
        }

        if (scalar.Double is { } value)
        {
            return value;
        }

        if (!string.IsNullOrWhiteSpace(scalar.String))
        {
            var token = scalar.String.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();

            if (double.TryParse(token, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }
        }

        return 0;
    }
}
