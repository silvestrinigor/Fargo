using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Verifies the stock, mass and volume calculations through the public HTTP client, for both entity-tracked and
/// event-tracked articles, and checks the rule that a variation, pack or kit takes its source article's tracking
/// mode.
/// </summary>
/// <remarks>
/// This scenario is the baseline for the kit-assembly work (see plans/gap-09-kit-assembly.md). Later phases add
/// steps for lost items, lost containers and assembly. Counts are asserted exactly; mass and volume are asserted to
/// be present and to move in the right direction when stock changes, because the server normalises units.
/// </remarks>
internal sealed class StockCalculationScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    private const int ArticleTypeDefault = 1;
    private const int ArticleTypeVariation = 2;
    private const int ArticleTypeContainer = 5;

    private const int TrackingEntity = 1;
    private const int TrackingEvent = 2;

    // ArticleItemEventType codes (Fargo.Core Events/Items/ArticleItemEventType).
    private const int EventTypeAdded = 2;
    private const int EventTypeRemoved = 3;

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await VerifyEntityTrackedMassAndVolumeAsync(cancellationToken);
        await VerifyEventTrackedStockAndMassAsync(cancellationToken);
        await VerifyDerivedArticleTrackingModeAsync(cancellationToken);
    }

    private async Task VerifyEntityTrackedMassAndVolumeAsync(CancellationToken cancellationToken)
    {
        Log.Step("Stock: entity-tracked mass and volume in a container");

        // One unit is 2 kg and 0.1 x 0.1 x 0.1 m = 0.001 m3.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("stock-entity"),
                ArticleType = ArticleTypeDefault,
                Mass = new ArticleCreateDto_mass { Value = 2, Unit = "kg" },
                Dimension = new ArticleDimensionDto
                {
                    LengthX = new ArticleDimensionDto_lengthX { Value = 0.1, Unit = "m" },
                    LengthY = new ArticleDimensionDto_lengthY { Value = 0.1, Unit = "m" },
                    LengthZ = new ArticleDimensionDto_lengthZ { Value = 0.1, Unit = "m" },
                },
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create entity-tracked article.");

        var shelf = await CreateContainerAsync("stock-shelf", cancellationToken);

        // Place three units in the shelf.
        var items = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            items.Add(await _admin.V1.Items.PostAsync(
                new ItemCreateDto { ArticleGuid = article, ParentItemContainerGuid = shelf },
                cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("Failed to create item."));
        }

        var afterThree = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [shelf];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(3d, afterThree?.TotalCount, "entity: shelf holds 3 units");

        var usageThree = await _admin.V1.Items[shelf].Usage.GetAsync(cancellationToken: cancellationToken);
        var massThree = usageThree?.Mass?.Used?.Value;
        var volumeThree = usageThree?.Volume?.Used?.Value;
        _check.That(massThree is > 0, "entity: shelf used mass is known and positive");
        _check.That(volumeThree is > 0, "entity: shelf used volume is known and positive");

        // Remove one unit from the container; the count drops to 2 and the mass and volume drop with it.
        await _admin.V1.Items[items[0]].Location.DeleteAsync(cancellationToken: cancellationToken);

        var afterTwo = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [shelf];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(2d, afterTwo?.TotalCount, "entity: shelf holds 2 units after removing one");

        var usageTwo = await _admin.V1.Items[shelf].Usage.GetAsync(cancellationToken: cancellationToken);
        _check.That(usageTwo?.Mass?.Used?.Value < massThree, "entity: used mass dropped after removing a unit");
        _check.That(usageTwo?.Volume?.Used?.Value < volumeThree, "entity: used volume dropped after removing a unit");
    }

    private async Task VerifyEventTrackedStockAndMassAsync(CancellationToken cancellationToken)
    {
        Log.Step("Stock: event-tracked net stock and mass in a container");

        // One unit is 1 kg; event stock is a quantity, so mass is quantity x unit mass.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("stock-event"),
                ArticleType = ArticleTypeDefault,
                TrackingMode = TrackingEvent,
                Mass = new ArticleCreateDto_mass { Value = 1, Unit = "kg" },
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create event-tracked article.");

        var bin = await CreateContainerAsync("stock-bin", cancellationToken);

        // Add 10 units of stock.
        await _admin.V1.ArticleItemEvents.PostAsync(
            new ArticleItemEventCreateDto
            {
                ArticleGuid = article,
                EventType = EventTypeAdded,
                Quantity = new Scalar { Double = 10 },
                ItemContainerGuid = bin,
            },
            cancellationToken: cancellationToken);

        var afterAdd = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [bin];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(10d, afterAdd?.TotalCount, "event: bin holds a net 10 units");

        var usageAdd = await _admin.V1.Items[bin].Usage.GetAsync(cancellationToken: cancellationToken);
        var massAdd = usageAdd?.Mass?.Used?.Value;
        _check.That(massAdd is > 0, "event: bin used mass is known and positive");

        // Remove 4 units; the net drops to 6 and the mass drops with it.
        await _admin.V1.ArticleItemEvents.PostAsync(
            new ArticleItemEventCreateDto
            {
                ArticleGuid = article,
                EventType = EventTypeRemoved,
                Quantity = new Scalar { Double = 4 },
                ItemContainerGuid = bin,
            },
            cancellationToken: cancellationToken);

        var afterRemove = await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [bin];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken);
        _check.Equal(6d, afterRemove?.TotalCount, "event: bin holds a net 6 units after removing 4");

        var usageRemove = await _admin.V1.Items[bin].Usage.GetAsync(cancellationToken: cancellationToken);
        _check.That(usageRemove?.Mass?.Used?.Value < massAdd, "event: used mass dropped after removing stock");
    }

    private async Task VerifyDerivedArticleTrackingModeAsync(CancellationToken cancellationToken)
    {
        Log.Step("Stock: a variation takes its source article's tracking mode");

        var eventSource = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("tm-event-source"),
                ArticleType = ArticleTypeDefault,
                TrackingMode = TrackingEvent,
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create event-tracked source article.");

        // A variation with no tracking mode inherits the source's (Event).
        var variation = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("tm-variation"),
                ArticleType = ArticleTypeVariation,
                Variation = new ArticleVariationDto { FromArticleGuid = eventSource },
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create variation article.");

        var variationDto = await _admin.V1.Articles[variation].GetAsync(cancellationToken: cancellationToken);
        _check.Equal(TrackingEvent, variationDto?.TrackingMode, "variation of an event-tracked article is event-tracked");

        // A variation that sets a tracking mode different from the source is rejected.
        await _check.DeniedAsync(
            "a variation with a tracking mode different from its source is rejected",
            () => _admin.V1.Articles.PostAsync(
                new ArticleCreateDto
                {
                    Name = N("tm-mismatch"),
                    ArticleType = ArticleTypeVariation,
                    Variation = new ArticleVariationDto { FromArticleGuid = eventSource },
                    TrackingMode = TrackingEntity,
                },
                cancellationToken: cancellationToken),
            400);
    }

    private async Task<Guid> CreateContainerAsync(string baseName, CancellationToken cancellationToken)
    {
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N(baseName), ArticleType = ArticleTypeContainer },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container article.");

        return await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container item.");
    }

    private string N(string baseName) => $"{baseName}-{_tag}";
}
