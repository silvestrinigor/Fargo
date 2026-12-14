using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Exercises and verifies the event-based (event-tracked) workflow end to end:
///
///  1. Create an event-tracked article ("bulk-grain") and two container items.
///  2. Record an Added event (stock enters container A), a Moved event (a
///     transfer between containers, stored as two events sharing a correlation:
///     StockMovedTo owned by A and StockMovedFrom owned by B) and a Removed event
///     (stock leaves container B for good). Event-tracked stock always lives in a
///     container, so every call names the container(s) it uses.
///  3. Verify the computed inventory matches the net of the event quantities:
///       - article total  = created Ã¢Ë†â€™ deleted
///       - per container   = quantity in Ã¢Ë†â€™ quantity out
///       - a transfer between two containers nets zero at the article level
///       - point-in-time ('at') reflects only events up to that instant
///  4. List stock events and verify the recorded set and the filters.
///
/// Plan (quantities), article total tracked on the right:
///   E1 added     A         +100     A=100           total=100
///   E2 moved     A -> B       40      A=60,  B=40      total=100 (unchanged)
///   E3 removed   B           -10      A=60,  B=30      total=90
/// </summary>
internal sealed class StockEventScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    private const int TrackingEvent = 2;

    // StockEventType codes of the stock events (Fargo.Core StockEventType).
    private const int EventStockMovedTo = 3;
    private const int EventStockMovedFrom = 4;

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    private Guid _moveCorrelation;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Event-tracked article.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("bulk-grain"),
                TrackingMode = TrackingEvent,
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create event-tracked article.");

        Log.Step($"Item events: created event-tracked article {Short(article)}");

        var containerA = await CreateContainerAsync("event-ContainerA", cancellationToken);
        var containerB = await CreateContainerAsync("event-ContainerB", cancellationToken);

        await RecordEventsAndVerifyAsync(article, containerA, containerB, cancellationToken);

        await VerifyEventListAsync(article, containerA, containerB, cancellationToken);
    }

    private async Task RecordEventsAndVerifyAsync(
        Guid article, Guid containerA, Guid containerB, CancellationToken cancellationToken)
    {
        Log.Step("Item events: recording add + move + remove events");

        // Snapshot BEFORE any event: computed inventory should be 0 here.
        var beforeEvents = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        // E1: add 100 to A. total=100, A=100.
        RequireId(
            await _admin.V1.StockEvents.Added.PostAsync(
                new StockIncreaseDto
                {
                    ArticleGuid = article,
                    Quantity = new Scalar { Double = 100 },
                    ItemContainerGuid = containerA,
                },
                cancellationToken: cancellationToken),
            "stock added event");

        var afterCreation = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        // E2: move 40 from A to B. total unchanged (100), A=60, B=40. The call returns the
        // correlation guid shared by the StockMovedTo (A) and StockMovedFrom (B) events.
        _moveCorrelation = RequireId(
            await _admin.V1.StockEvents.Moved.PostAsync(
                new StockMoveDto
                {
                    ArticleGuid = article,
                    Quantity = new Scalar { Double = 40 },
                    FromItemContainerGuid = containerA,
                    ToItemContainerGuid = containerB,
                },
                cancellationToken: cancellationToken),
            "stock moved correlation");

        // E3: remove 10 from B (out of the system). total=90, B=30.
        RequireId(
            await _admin.V1.StockEvents.Removed.PostAsync(
                new StockDecreaseDto
                {
                    ArticleGuid = article,
                    Quantity = new Scalar { Double = 10 },
                    ItemContainerGuid = containerB,
                },
                cancellationToken: cancellationToken),
            "stock removed event");

        // A move or add without its containers is rejected: stock always lives in a container.
        await _check.DeniedAsync(
            "an add without a container is rejected",
            () => _admin.V1.StockEvents.Added.PostAsync(
                new StockIncreaseDto { ArticleGuid = article, Quantity = new Scalar { Double = 1 } },
                cancellationToken: cancellationToken),
            400);
        await _check.DeniedAsync(
            "a move with only a destination is rejected",
            () => _admin.V1.StockEvents.Moved.PostAsync(
                new StockMoveDto
                {
                    ArticleGuid = article,
                    Quantity = new Scalar { Double = 1 },
                    ToItemContainerGuid = containerA,
                },
                cancellationToken: cancellationToken),
            400);        // ----- Assertions on the computed (live) inventory -----

        // Article total across the whole system = created (100) Ã¢Ë†â€™ deleted (10) = 90.
        var total = await _admin.V1.Articles[article].Inventory
            .GetAsync(cancellationToken: cancellationToken);
        _check.Equal(90d, total?.Active, "event article total inventory = 90 (100 created Ã¢Ë†â€™ 10 deleted)");

        // Container A net = +100 (creation) Ã¢Ë†â€™ 40 (transfer out) = 60.
        var invA = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [containerA];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(60d, invA?.Active, "Container A net = 60 (+100 Ã¢Ë†â€™40)");

        // Container B net = +40 (transfer in) Ã¢Ë†â€™ 10 (deletion) = 30.
        var invB = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [containerB];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(30d, invB?.Active, "Container B net = 30 (+40 Ã¢Ë†â€™10)");

        // Container inventory endpoint reports the same per-article net for A and B.
        var containerAInv = await _admin.V1.Items[containerA].Inventory
            .GetAsync(cancellationToken: cancellationToken) ?? [];
        _check.Equal(60d, containerAInv.FirstOrDefault(r => r.ArticleGuid == article)?.TotalCount,
            "Container A inventory endpoint net = 60");

        var containerBInv = await _admin.V1.Items[containerB].Inventory
            .GetAsync(cancellationToken: cancellationToken) ?? [];
        _check.Equal(30d, containerBInv.FirstOrDefault(r => r.ArticleGuid == article)?.TotalCount,
            "Container B inventory endpoint net = 30");

        // ----- Point-in-time assertions -----

        // Before any event: computed inventory = 0.
        var atBeforeEvents = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
            cfg.QueryParameters.At = beforeEvents, cancellationToken);
        _check.Equal(0d, atBeforeEvents?.Active,
            "point-in-time before any event = 0");

        // Just after the creation (before transfer/deletion): total = 100.
        var atAfterCreation = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
            cfg.QueryParameters.At = afterCreation, cancellationToken);
        _check.Equal(100d, atAfterCreation?.Active,
            "point-in-time after creation = 100 (before the deletion)");
    }

    private async Task VerifyEventListAsync(Guid article, Guid containerA, Guid containerB, CancellationToken cancellationToken)
    {
        Log.Step("Item events: listing and filtering the recorded stock events");

        // All events for the article: 1 added + 2 for the move (MovedTo, MovedFrom) + 1 removed = 4.
        await _check.AllowedAsync("admin lists stock events for the article", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(4, page?.Items?.Count ?? 0, "article has 4 stock events total (the move is two)");
        });

        // Filter by event type: one StockMovedTo and one StockMovedFrom.
        await _check.AllowedAsync("admin lists StockMovedTo events only", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.EventType = EventStockMovedTo;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(1, page?.Items?.Count ?? 0, "article has 1 StockMovedTo event");
            _check.Equal(containerA, page?.Items?.FirstOrDefault()?.ContainerGuid, "StockMovedTo is owned by the origin container");
        });

        await _check.AllowedAsync("admin lists StockMovedFrom events only", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.EventType = EventStockMovedFrom;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(1, page?.Items?.Count ?? 0, "article has 1 StockMovedFrom event");
            _check.Equal(containerB, page?.Items?.FirstOrDefault()?.ContainerGuid, "StockMovedFrom is owned by the destination container");
        });

        // The move's correlation guid groups exactly its two events.
        await _check.AllowedAsync("admin lists the events of the move by correlation", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.CorrelationGuid = _moveCorrelation;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(2, page?.Items?.Count ?? 0, "the move correlation groups 2 events");
        });

        // Filter by owning container: A owns the Added and the StockMovedTo; B owns the StockMovedFrom and the Removed.
        await _check.AllowedAsync("admin lists the stock events of container A", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.ContainerGuid = containerA;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(2, page?.Items?.Count ?? 0, "container A owns 2 stock events (added, moved to)");
        });

        await _check.AllowedAsync("admin lists the stock events of container B", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.ContainerGuid = containerB;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(2, page?.Items?.Count ?? 0, "container B owns 2 stock events (moved from, removed)");
        });
    }

    private static Guid RequireId(Guid? id, string what)
    {
        if (id is null || id == Guid.Empty)
        {
            throw new InvalidOperationException($"Creating the {what} returned no identifier.");
        }

        return id.Value;
    }
    private async Task<Guid> CreateContainerAsync(string baseName, CancellationToken cancellationToken)
    {
        var articleGuid = await _admin.V1.Articles.Container.PostAsync(
            new ArticleCreateContainerDto { Name = N(baseName) },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container article.");

        var itemGuid = await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = articleGuid },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container item.");

        return itemGuid;
    }

    private string N(string baseName) => $"{baseName}-{_tag}";

    private static string Short(Guid guid) => guid.ToString("N")[..8];
}
