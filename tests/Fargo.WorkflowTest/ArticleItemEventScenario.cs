using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Exercises and verifies the event-based (event-tracked) workflow end to end:
///
///  1. Create an event-tracked article ("bulk-grain") and two container items.
///  2. Record a Creation event (stock enters container A), a Moviment event (a
///     transfer between containers) and a Deletion event (stock leaves container B
///     for good). Event-tracked stock always lives in a container, so every event
///     names the container(s) it uses.
///  3. Verify the computed inventory matches the net of the event quantities:
///       - article total  = created − deleted
///       - per container   = quantity in − quantity out
///       - a transfer between two containers nets zero at the article level
///       - point-in-time ('at') reflects only events up to that instant
///  4. List item events and verify the recorded set and the filters.
///
/// Plan (quantities), article total tracked on the right:
///   E1 creation  A         +100     A=100           total=100
///   E2 transfer  A -> B       40      A=60,  B=40      total=100 (unchanged)
///   E3 deletion  B           -10      A=60,  B=30      total=90
/// </summary>
internal sealed class ArticleItemEventScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    private const int ArticleTypeDefault = 1;
    private const int ArticleTypeContainer = 5;
    private const int TrackingEvent = 2;

    private const int EventMoviment = 1;
    private const int EventCreation = 2;
    private const int EventDeletion = 3;

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // Event-tracked article.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("bulk-grain"),
                ArticleType = ArticleTypeDefault,
                TrackingMode = TrackingEvent,
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create event-tracked article.");

        Log.Step($"Item events: created event-tracked article {Short(article)}");

        var containerA = await CreateContainerAsync("event-ContainerA", cancellationToken);
        var containerB = await CreateContainerAsync("event-ContainerB", cancellationToken);

        await RecordEventsAndVerifyAsync(article, containerA, containerB, cancellationToken);
        await VerifyEventListAsync(article, cancellationToken);
    }

    private async Task RecordEventsAndVerifyAsync(
        Guid article, Guid containerA, Guid containerB, CancellationToken cancellationToken)
    {
        Log.Step("Item events: recording creation + movement + deletion events");

        // Snapshot BEFORE any event: computed inventory should be 0 here.
        var beforeEvents = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        // E1: creation of 100 in A. total=100, A=100.
        await PostEventAsync(article, new ArticleItemEventCreateDto
        {
            EventType = EventCreation,
            Quantity = new Scalar { Double = 100 },
            ItemContainerGuid = containerA,
        }, cancellationToken);

        var afterCreation = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        // E2: transfer 40 from A to B. total unchanged (100), A=60, B=40.
        await PostEventAsync(article, new ArticleItemEventCreateDto
        {
            EventType = EventMoviment,
            Quantity = new Scalar { Double = 40 },
            FromItemContainerGuid = containerA,
            ToItemContainerGuid = containerB,
        }, cancellationToken);

        // E3: deletion of 10 from B (out of the system). total=90, B=30.
        await PostEventAsync(article, new ArticleItemEventCreateDto
        {
            EventType = EventDeletion,
            Quantity = new Scalar { Double = 10 },
            ItemContainerGuid = containerB,
        }, cancellationToken);

        // A movement or deletion without its containers is rejected: stock always lives in a container.
        await _check.DeniedAsync(
            "a creation without a container is rejected",
            () => _admin.V1.ArticleItemEvents.PostAsync(
                new ArticleItemEventCreateDto { ArticleGuid = article, EventType = EventCreation, Quantity = new Scalar { Double = 1 } },
                cancellationToken: cancellationToken),
            400);
        await _check.DeniedAsync(
            "a movement with only a destination is rejected",
            () => _admin.V1.ArticleItemEvents.PostAsync(
                new ArticleItemEventCreateDto
                {
                    ArticleGuid = article,
                    EventType = EventMoviment,
                    Quantity = new Scalar { Double = 1 },
                    ToItemContainerGuid = containerA,
                },
                cancellationToken: cancellationToken),
            400);
        // ----- Assertions on the computed (live) inventory -----

        // Article total across the whole system = created (100) − deleted (10) = 90.
        var total = await _admin.V1.Articles[article.ToString()].Inventory
            .GetAsync(cancellationToken: cancellationToken);
        _check.Equal(90d, total?.TotalCount, "event article total inventory = 90 (100 created − 10 deleted)");

        // Container A net = +100 (creation) − 40 (transfer out) = 60.
        var invA = await _admin.V1.Articles[article.ToString()].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [containerA];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(60d, invA?.TotalCount, "Container A net = 60 (+100 −40)");

        // Container B net = +40 (transfer in) − 10 (deletion) = 30.
        var invB = await _admin.V1.Articles[article.ToString()].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [containerB];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(30d, invB?.TotalCount, "Container B net = 30 (+40 −10)");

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
        var atBeforeEvents = await _admin.V1.Articles[article.ToString()].Inventory.GetAsync(cfg =>
            cfg.QueryParameters.At = beforeEvents, cancellationToken);
        _check.Equal(0d, atBeforeEvents?.TotalCount,
            "point-in-time before any event = 0");

        // Just after the creation (before transfer/deletion): total = 100.
        var atAfterCreation = await _admin.V1.Articles[article.ToString()].Inventory.GetAsync(cfg =>
            cfg.QueryParameters.At = afterCreation, cancellationToken);
        _check.Equal(100d, atAfterCreation?.TotalCount,
            "point-in-time after creation = 100 (before the deletion)");
    }
    private async Task VerifyEventListAsync(Guid article, CancellationToken cancellationToken)
    {
        Log.Step("Item events: listing and filtering the recorded events");

        // All events for the article: 1 creation + 1 moviment + 1 deletion = 3.
        await _check.AllowedAsync("admin lists item events for the article", async () =>
        {
            var page = await _admin.V1.ArticleItemEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(3, page?.Items?.Count ?? 0, "article has 3 item events total");
        });

        // Filter to movement events only: 1.
        await _check.AllowedAsync("admin lists movement events only", async () =>
        {
            var page = await _admin.V1.ArticleItemEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.EventType = EventMoviment;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 50;
            }, cancellationToken);

            _check.Equal(1, page?.Items?.Count ?? 0, "article has 1 movement event");
        });
    }

    private async Task PostEventAsync(Guid articleGuid, ArticleItemEventCreateDto dto, CancellationToken cancellationToken)
    {
        dto.ArticleGuid = articleGuid;
        var guid = await _admin.V1.ArticleItemEvents.PostAsync(dto, cancellationToken: cancellationToken);

        if (guid is null || guid == Guid.Empty)
        {
            throw new InvalidOperationException("Item event creation returned no identifier.");
        }
    }

    private async Task<Guid> CreateContainerAsync(string baseName, CancellationToken cancellationToken)
    {
        var articleGuid = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N(baseName), ArticleType = ArticleTypeContainer },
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
