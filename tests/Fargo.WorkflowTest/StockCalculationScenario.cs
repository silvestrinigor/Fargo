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
    private const int ArticleTypeKit = 4;
    private const int ItemStatusConsumed = 3;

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

        await VerifyLostContainerStockAsync(cancellationToken);

        await VerifyEntityTrackedAssemblyAsync(cancellationToken);

        await VerifyEventTrackedAssemblyAsync(cancellationToken);
    }

    private async Task VerifyLostContainerStockAsync(CancellationToken cancellationToken)
    {
        Log.Step("Stock: a lost container drops its contents out of the article total and of the containers above it");

        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("lost-widget"), ArticleType = ArticleTypeDefault },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create article.");

        var shelf = await CreateContainerAsync("lost-shelf", cancellationToken);
        var inner = await CreateContainerInAsync("lost-inner", shelf, cancellationToken);

        // Two units in the inner box, one directly in the shelf, one loose: four active units of the article.
        var inInner1 = await CreateItemAsync(article, inner, cancellationToken);
        await CreateItemAsync(article, inner, cancellationToken);

        await CreateItemAsync(article, shelf, cancellationToken);

        await CreateItemAsync(article, null, cancellationToken);

        async Task<double?> ArticleTotalAsync()
            => (await _admin.V1.Articles[article].Inventory.GetAsync(cancellationToken: cancellationToken))?.Active;

        async Task<double?> InTreeAsync(Guid container)
            => (await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
            {
                cfg.QueryParameters.InsideItemContainerGuids = [container];
                cfg.QueryParameters.IncludeDescendents = true;
            }, cancellationToken))?.Active;

        async Task<double?> LostTotalAsync()
            => (await _admin.V1.Articles[article].Inventory.GetAsync(cancellationToken: cancellationToken))?.Lost;

        async Task<double?> LostInTreeAsync(Guid container)
            => (await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
            {
                cfg.QueryParameters.InsideItemContainerGuids = [container];
                cfg.QueryParameters.IncludeDescendents = true;
            }, cancellationToken))?.Lost;

        _check.Equal(4d, await ArticleTotalAsync(), "lost: article total is 4 before anything is lost");

        _check.Equal(3d, await InTreeAsync(shelf), "lost: the shelf and its nested box hold 3");

        _check.Equal(2d, await InTreeAsync(inner), "lost: the inner box holds 2");

        _check.Equal(0d, await LostTotalAsync(), "lost: nothing is lost before anything is lost");

        // Lose the inner container (the same endpoint as losing any item).
        await _admin.V1.Items[inner].Lost.PutAsync(new ItemSetLostDto { IsLost = true }, cancellationToken: cancellationToken);

        _check.Equal(2d, await ArticleTotalAsync(), "lost: the two units in the lost box drop out of the article total");

        _check.Equal(1d, await InTreeAsync(shelf), "lost: counting the shelf stops at the lost box, leaving its own 1 unit");

        _check.Equal(2d, await InTreeAsync(inner), "lost: querying the lost box itself still counts its 2 units, because it is the scope");

        _check.Equal(2d, await LostTotalAsync(), "lost: the two units in the lost box count as lost in the article total");

        _check.Equal(2d, await LostInTreeAsync(shelf), "lost: the shelf sees the two units of the lost box as lost");

        _check.Equal(0d, await LostInTreeAsync(inner), "lost: the lost box queried on its own has nothing lost, because it is the scope");

        var flagged = await _admin.V1.Items[inInner1].GetAsync(cancellationToken: cancellationToken);
        _check.That(flagged?.InsideLostContainer == true, "lost: an item inside the lost box is flagged insideLostContainer");

        _check.Equal(1, flagged?.Status, "lost: that item keeps its own active status");

        // Find the container again: its contents come back into the totals above it.
        await _admin.V1.Items[inner].Lost.PutAsync(new ItemSetLostDto { IsLost = false }, cancellationToken: cancellationToken);

        _check.Equal(4d, await ArticleTotalAsync(), "lost: finding the box restores the article total to 4");

        _check.Equal(3d, await InTreeAsync(shelf), "lost: finding the box restores the shelf count to 3");

        _check.Equal(0d, await LostTotalAsync(), "lost: finding the box clears the lost figure");

        var unflagged = await _admin.V1.Items[inInner1].GetAsync(cancellationToken: cancellationToken);
        _check.That(unflagged?.InsideLostContainer != true, "lost: the item is no longer flagged once the box is found");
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
        _check.Equal(3d, afterThree?.Active, "entity: shelf holds 3 units");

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
        _check.Equal(2d, afterTwo?.Active, "entity: shelf holds 2 units after removing one");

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
        _check.Equal(10d, afterAdd?.Active, "event: bin holds a net 10 units");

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
        _check.Equal(6d, afterRemove?.Active, "event: bin holds a net 6 units after removing 4");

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

    private async Task<double?> ActiveInAsync(Guid article, Guid container, CancellationToken cancellationToken)
        => (await _admin.V1.Articles[article].Inventory.GetAsync(cfg =>
        {
            cfg.QueryParameters.InsideItemContainerGuids = [container];
            cfg.QueryParameters.IncludeDescendents = false;
        }, cancellationToken))?.Active;

    private async Task<(Guid Kit, Guid Screw, Guid Plate)> CreateKitAsync(string baseName, int trackingMode, CancellationToken cancellationToken)
    {
        var screw = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N($"{baseName}-screw"), ArticleType = ArticleTypeDefault, TrackingMode = trackingMode },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the screw article.");

        var plate = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N($"{baseName}-plate"), ArticleType = ArticleTypeDefault, TrackingMode = trackingMode },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the plate article.");

        var kit = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N($"{baseName}-kit"),
                ArticleType = ArticleTypeKit,
                KitComponents =
                [
                    new ArticleKitComponentDto { ArticleGuid = screw, Quantity = new Scalar { Double = 2 } },
                    new ArticleKitComponentDto { ArticleGuid = plate, Quantity = new Scalar { Double = 1 } },
                ],
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create the kit article.");

        return (kit, screw, plate);
    }

    private async Task VerifyEntityTrackedAssemblyAsync(CancellationToken cancellationToken)
    {
        Log.Step("Stock: assembling and disassembling an entity-tracked kit");

        var (kit, screw, plate) = await CreateKitAsync("asm-entity", TrackingEntity, cancellationToken);
        var shelf = await CreateContainerAsync("asm-shelf", cancellationToken);
        var dock = await CreateContainerAsync("asm-dock", cancellationToken);
        var back = await CreateContainerAsync("asm-back", cancellationToken);

        var screws = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            screws.Add(await CreateItemAsync(screw, shelf, cancellationToken));
        }

        var plates = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            plates.Add(await CreateItemAsync(plate, shelf, cancellationToken));
        }

        // One kit from explicit items.
        var first = await _admin.V1.Articles[kit].Assemble.PostAsync(
            new ArticleAssembleDto
            {
                Quantity = new Scalar { Double = 1 },
                SourceContainerGuid = shelf,
                DestinationContainerGuid = dock,
                ComponentItemGuids = [screws[0], screws[1], plates[0]],
            },
            cancellationToken: cancellationToken);

        _check.That(first is not null, "assembly: assembling returns the assembly guid");

        _check.Equal(3d, await ActiveInAsync(screw, shelf, cancellationToken), "assembly: 2 of 5 screws are consumed");

        _check.Equal(2d, await ActiveInAsync(plate, shelf, cancellationToken), "assembly: 1 of 3 plates is consumed");

        _check.Equal(1d, await ActiveInAsync(kit, dock, cancellationToken), "assembly: the kit counts in the destination");

        var consumed = await _admin.V1.Items[screws[0]].GetAsync(cancellationToken: cancellationToken);
        _check.Equal(ItemStatusConsumed, consumed?.Status, "assembly: a consumed component has the Consumed status");

        _check.That(consumed?.ParentContainerGuid is { } parent && parent != shelf, "assembly: a consumed component lives inside the kit item");

        await _check.DeniedAsync(
            "assembly: a consumed item cannot be deleted",
            () => _admin.V1.Items[screws[0]].DeleteAsync(cancellationToken: cancellationToken),
            400);

        var record = first is { } assemblyGuid
            ? await _admin.V1.Assemblies[assemblyGuid].GetAsync(cancellationToken: cancellationToken)
            : null;
        _check.Equal(kit, record?.ArticleGuid, "assembly: the assembly record names the kit article");

        // One more kit, taking the items automatically.
        await _admin.V1.Articles[kit].Assemble.PostAsync(
            new ArticleAssembleDto
            {
                Quantity = new Scalar { Double = 1 },
                SourceContainerGuid = shelf,
                DestinationContainerGuid = dock,
            },
            cancellationToken: cancellationToken);

        _check.Equal(1d, await ActiveInAsync(screw, shelf, cancellationToken), "assembly: 1 screw is left after two kits");

        _check.Equal(2d, await ActiveInAsync(kit, dock, cancellationToken), "assembly: two kits count in the destination");

        await _check.DeniedAsync(
            "assembly: assembling with too little stock is rejected",
            () => _admin.V1.Articles[kit].Assemble.PostAsync(
                new ArticleAssembleDto
                {
                    Quantity = new Scalar { Double = 1 },
                    SourceContainerGuid = shelf,
                    DestinationContainerGuid = dock,
                },
                cancellationToken: cancellationToken),
            400);

        // Take one kit apart into another container: the components count again there.
        await _admin.V1.Articles[kit].Disassemble.PostAsync(
            new ArticleDisassembleDto
            {
                Quantity = new Scalar { Double = 1 },
                SourceContainerGuid = dock,
                DestinationContainerGuid = back,
            },
            cancellationToken: cancellationToken);

        _check.Equal(1d, await ActiveInAsync(kit, dock, cancellationToken), "disassembly: one kit is left");

        _check.Equal(2d, await ActiveInAsync(screw, back, cancellationToken), "disassembly: the screws count again in the destination");

        _check.Equal(1d, await ActiveInAsync(plate, back, cancellationToken), "disassembly: the plate counts again in the destination");

        // Deleting the remaining kit item deletes the components consumed into it.
        var kitItems = await _admin.V1.Items.GetAsync(cfg => cfg.QueryParameters.Search = N("asm-entity-kit"), cancellationToken);
        var kitItem = kitItems?.Items?.FirstOrDefault(i => i.ArticleGuid == kit)?.Guid;
        _check.That(kitItem is not null, "assembly: the remaining kit item can be found");

        if (kitItem is { } toDelete)
        {
            await _admin.V1.Items[toDelete].DeleteAsync(cancellationToken: cancellationToken);

            _check.Equal(0d, await ActiveInAsync(kit, dock, cancellationToken), "assembly: the deleted kit no longer counts");
        }

        var records = await _admin.V1.Assemblies.GetAsync(cfg => cfg.QueryParameters.ArticleGuid = kit, cancellationToken);
        _check.Equal(3, records?.TotalCount, "assembly: two assemblies and one disassembly are recorded for the kit");
    }

    private async Task VerifyEventTrackedAssemblyAsync(CancellationToken cancellationToken)
    {
        Log.Step("Stock: assembling and disassembling an event-tracked kit");

        var (kit, screw, plate) = await CreateKitAsync("asm-event", TrackingEvent, cancellationToken);
        var bin = await CreateContainerAsync("asm-event-bin", cancellationToken);
        var dock = await CreateContainerAsync("asm-event-dock", cancellationToken);

        foreach (var (article, quantity) in new[] { (screw, 10d), (plate, 5d) })
        {
            await _admin.V1.ArticleItemEvents.PostAsync(
                new ArticleItemEventCreateDto
                {
                    ArticleGuid = article,
                    EventType = EventTypeAdded,
                    Quantity = new Scalar { Double = quantity },
                    ItemContainerGuid = bin,
                },
                cancellationToken: cancellationToken);
        }

        await _admin.V1.Articles[kit].Assemble.PostAsync(
            new ArticleAssembleDto
            {
                Quantity = new Scalar { Double = 3 },
                SourceContainerGuid = bin,
                DestinationContainerGuid = dock,
            },
            cancellationToken: cancellationToken);

        _check.Equal(4d, await ActiveInAsync(screw, bin, cancellationToken), "event assembly: 6 of 10 screws are consumed");

        _check.Equal(2d, await ActiveInAsync(plate, bin, cancellationToken), "event assembly: 3 of 5 plates are consumed");

        _check.Equal(3d, await ActiveInAsync(kit, dock, cancellationToken), "event assembly: the kit counts in the destination");

        await _check.DeniedAsync(
            "event assembly: assembling with too little stock is rejected",
            () => _admin.V1.Articles[kit].Assemble.PostAsync(
                new ArticleAssembleDto
                {
                    Quantity = new Scalar { Double = 3 },
                    SourceContainerGuid = bin,
                    DestinationContainerGuid = dock,
                },
                cancellationToken: cancellationToken),
            400);

        await _admin.V1.Articles[kit].Disassemble.PostAsync(
            new ArticleDisassembleDto
            {
                Quantity = new Scalar { Double = 1 },
                SourceContainerGuid = dock,
                DestinationContainerGuid = bin,
            },
            cancellationToken: cancellationToken);

        _check.Equal(2d, await ActiveInAsync(kit, dock, cancellationToken), "event disassembly: two kits are left");

        _check.Equal(6d, await ActiveInAsync(screw, bin, cancellationToken), "event disassembly: the screws come back");

        _check.Equal(3d, await ActiveInAsync(plate, bin, cancellationToken), "event disassembly: the plate comes back");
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

    private async Task<Guid> CreateContainerInAsync(string baseName, Guid parentContainer, CancellationToken cancellationToken)
    {
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N(baseName), ArticleType = ArticleTypeContainer },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container article.");

        return await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article, ParentItemContainerGuid = parentContainer },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container item.");
    }

    private async Task<Guid> CreateItemAsync(Guid article, Guid? parentContainer, CancellationToken cancellationToken)
        => await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article, ParentItemContainerGuid = parentContainer },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create item.");

    private string N(string baseName) => $"{baseName}-{_tag}";
}
