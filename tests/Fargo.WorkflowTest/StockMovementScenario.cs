using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Exercises event-tracked stock moving across three containers, two of them
/// nested, over a chain of transfers. It goes beyond <see cref="StockEventScenario"/>
/// (two containers, one move) by checking three things that chain brings out:
/// how event stock rolls up from a nested container into the one above it, how a
/// point-in-time ('at') query reconstructs the net at each step of the chain,
/// and how each transfer's two events are grouped by their own correlation.
///
/// Containers (C sits inside B):
/// <code>
///   A (standalone)
///   B (standalone)
///     +-- C (nested in B)
/// </code>
/// Plan (net per container on the right; total tracked last):
/// <code>
///   E1 add    +100 -> A        A=100                      total=100
///   E2 move 60  A -> B         A=40,  B=60                total=100
///   E3 move 25  B -> C         A=40,  B=35, C=25          total=100
///   E4 move 15  A -> C         A=25,  B=35, C=40          total=100
///   E5 remove 10 from C        A=25,  B=35, C=30          total=90
/// </code>
/// With C nested in B, B-with-descendants = B direct + C: 60 at E3's time and 65 at the end.
/// </summary>
internal sealed class StockMovementScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    private const int TrackingEvent = 2;

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("flow-grain"), TrackingMode = TrackingEvent },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the event-tracked article.");

        Log.Step($"Stock movement: created event-tracked article {Short(article)} and three containers (C nested in B)");

        var a = await CreateContainerAsync("flow-A", null, cancellationToken);
        var b = await CreateContainerAsync("flow-B", null, cancellationToken);
        var c = await CreateContainerAsync("flow-C", b, cancellationToken);

        var (t0, t1, t2, t3, correlations) = await RecordChainAsync(article, a, b, c, cancellationToken);

        await VerifyLiveNetAsync(article, a, b, c, cancellationToken);

        await VerifyPointInTimeAsync(article, a, b, t0, t1, t2, t3, cancellationToken);

        await VerifyCorrelationsAndTotalAsync(article, correlations, cancellationToken);
    }

    private async Task<(DateTimeOffset T0, DateTimeOffset T1, DateTimeOffset T2, DateTimeOffset T3, Guid[] Correlations)>
        RecordChainAsync(Guid article, Guid a, Guid b, Guid c, CancellationToken cancellationToken)
    {
        Log.Step("Stock movement: recording the add + three transfers + removal");

        var t0 = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        await AddAsync(article, a, 100, cancellationToken);
        var t1 = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        var c2 = await MoveAsync(article, a, b, 60, cancellationToken);
        var t2 = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        var c3 = await MoveAsync(article, b, c, 25, cancellationToken);
        var t3 = DateTimeOffset.UtcNow;
        await Task.Delay(1200, cancellationToken);

        var c4 = await MoveAsync(article, a, c, 15, cancellationToken);
        await RemoveAsync(article, c, 10, cancellationToken);

        return (t0, t1, t2, t3, [c2, c3, c4]);
    }

    private async Task VerifyLiveNetAsync(Guid article, Guid a, Guid b, Guid c, CancellationToken cancellationToken)
    {
        Log.Step("Stock movement: verifying the live net per container and the nested roll-up");

        _check.Equal(90d, await TotalAsync(article, cancellationToken), "article total = 90 (100 in, 10 out)");
        _check.Equal(25d, await NetAsync(article, a, false, null, cancellationToken), "A net = 25");
        _check.Equal(35d, await NetAsync(article, b, false, null, cancellationToken), "B direct net = 35");
        _check.Equal(30d, await NetAsync(article, c, false, null, cancellationToken), "C net = 30");
        _check.Equal(65d, await NetAsync(article, b, true, null, cancellationToken),
            "B with descendants = 65 (35 direct + 30 in nested C)");
    }

    private async Task VerifyPointInTimeAsync(
        Guid article, Guid a, Guid b,
        DateTimeOffset t0, DateTimeOffset t1, DateTimeOffset t2, DateTimeOffset t3,
        CancellationToken cancellationToken)
    {
        Log.Step("Stock movement: reconstructing the net at each step with a point-in-time query");

        _check.Equal(0d, await TotalAtAsync(article, t0, cancellationToken), "as-of before any event: total = 0");

        _check.Equal(100d, await NetAsync(article, a, false, t1, cancellationToken), "as-of after the add: A = 100");
        _check.Equal(0d, await NetAsync(article, b, true, t1, cancellationToken), "as-of after the add: B (with descendants) = 0");

        _check.Equal(40d, await NetAsync(article, a, false, t2, cancellationToken), "as-of after A->B: A = 40");
        _check.Equal(60d, await NetAsync(article, b, true, t2, cancellationToken), "as-of after A->B: B (with descendants) = 60");

        _check.Equal(35d, await NetAsync(article, b, false, t3, cancellationToken), "as-of after B->C: B direct = 35");
        _check.Equal(60d, await NetAsync(article, b, true, t3, cancellationToken), "as-of after B->C: B with nested C = 60");

        _check.Equal(100d, await TotalAtAsync(article, t3, cancellationToken), "as-of mid-chain: total is still 100 (moves net zero)");
    }

    private async Task VerifyCorrelationsAndTotalAsync(Guid article, Guid[] correlations, CancellationToken cancellationToken)
    {
        Log.Step("Stock movement: each transfer's two events share a correlation; the article has eight events");

        foreach (var correlation in correlations)
        {
            await _check.AllowedAsync($"transfer correlation {Short(correlation)} groups its two events", async () =>
            {
                var page = await _admin.V1.StockEvents.GetAsync(cfg =>
                {
                    cfg.QueryParameters.CorrelationGuid = correlation;
                    cfg.QueryParameters.Page = 1;
                    cfg.QueryParameters.Limit = 50;
                }, cancellationToken);

                _check.Equal(2, page?.Items?.Count ?? 0, $"correlation {Short(correlation)} has 2 events");
            });
        }

        // 1 add + 3 moves (two events each) + 1 removal = 8.
        await _check.AllowedAsync("the article has eight stock events across the chain", async () =>
        {
            var page = await _admin.V1.StockEvents.GetAsync(cfg =>
            {
                cfg.QueryParameters.ArticleGuid = article;
                cfg.QueryParameters.Page = 1;
                cfg.QueryParameters.Limit = 100;
            }, cancellationToken);

            _check.Equal(8, page?.Items?.Count ?? 0, "article has 8 stock events (1 add + 3 moves x2 + 1 remove)");
        });
    }

    private async Task AddAsync(Guid article, Guid container, double quantity, CancellationToken cancellationToken) =>
        await _admin.V1.StockEvents.Added.PostAsync(
            new StockIncreaseDto
            {
                ArticleGuid = article,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
            },
            cancellationToken: cancellationToken);

    private async Task<Guid> MoveAsync(Guid article, Guid from, Guid to, double quantity, CancellationToken cancellationToken)
    {
        var correlation = await _admin.V1.StockEvents.Moved.PostAsync(
            new StockMoveDto
            {
                ArticleGuid = article,
                Quantity = new Scalar { Double = quantity },
                FromItemContainerGuid = from,
                ToItemContainerGuid = to,
            },
            cancellationToken: cancellationToken);

        if (correlation is null || correlation == Guid.Empty)
        {
            throw new InvalidOperationException("Recording the move returned no correlation identifier.");
        }

        return correlation.Value;
    }

    private async Task RemoveAsync(Guid article, Guid container, double quantity, CancellationToken cancellationToken) =>
        await _admin.V1.StockEvents.Removed.PostAsync(
            new StockDecreaseDto
            {
                ArticleGuid = article,
                Quantity = new Scalar { Double = quantity },
                ItemContainerGuid = container,
            },
            cancellationToken: cancellationToken);

    private async Task<double?> TotalAsync(Guid article, CancellationToken cancellationToken) =>
        (await _admin.V1.Articles[article].Inventory.GetAsync(cancellationToken: cancellationToken))?.Active;

    private async Task<double?> TotalAtAsync(Guid article, DateTimeOffset at, CancellationToken cancellationToken) =>
        (await _admin.V1.Articles[article].Inventory.GetAsync(
            cfg => cfg.QueryParameters.At = at, cancellationToken))?.Active;

    private async Task<double?> NetAsync(
        Guid article, Guid container, bool includeDescendents, DateTimeOffset? at, CancellationToken cancellationToken) =>
        (await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [container];
            cfg.QueryParameters.IncludeDescendents = includeDescendents;
            cfg.QueryParameters.At = at;
        }, cancellationToken))?.Active;

    private async Task<Guid> CreateContainerAsync(string baseName, Guid? parentContainer, CancellationToken cancellationToken)
    {
        var articleGuid = await _admin.V1.Articles.Container.PostAsync(
            new ArticleCreateContainerDto { Name = N(baseName) },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container article.");

        return await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = articleGuid, ParentItemContainerGuid = parentContainer },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container item.");
    }

    private string N(string baseName) => $"{baseName}-{_tag}";

    private static string Short(Guid guid) => guid.ToString("N")[..8];
}
