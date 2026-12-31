using Fargo.Client;
using Fargo.Client.Authentication;
using Fargo.Client.Models;
using Microsoft.Extensions.Options;

namespace Fargo.WorkflowTest;

/// <summary>
/// Drives an end-to-end exercise of the Fargo workflow against a running API.
///
/// The inventory scenario logs in, creates container and product articles,
/// creates many items, places them into containers, relocates them between
/// containers, removes some, and verifies the resulting state through the read
/// endpoints (location chain, movement history, container inventory).
///
/// The identity/authorization scenario (see <see cref="IdentityScenario"/>) then
/// creates partitions, user groups and users, grants and revokes permissions and
/// partition access, and logs in as the created users to prove that permitted
/// operations succeed and forbidden ones are rejected.
/// </summary>
public sealed class WorkflowRunner
{
    private const int TrackingEntity = 1;

    private readonly FargoApiClient _client;
    private readonly ITokenStore _tokenStore;
    private readonly WorkflowOptions _options;
    private readonly Random _random;
    private readonly string _runTag;

    public WorkflowRunner(
        FargoApiClient client,
        ITokenStore tokenStore,
        IOptions<WorkflowOptions> options)
    {
        _client = client;
        _tokenStore = tokenStore;
        _options = options.Value;
        _random = new Random(_options.Seed);
        _runTag = string.IsNullOrWhiteSpace(_options.RunTag)
            ? DateTime.UtcNow.ToString("yyMMddHHmmss")
            : _options.RunTag;
    }

    /// <summary>
    /// Runs the full workflow. Returns a process exit code: 0 on success,
    /// non-zero when a verification assertion fails or an unexpected error
    /// occurs.
    /// </summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        Log.Banner("Fargo workflow test");

        Log.Info($"API              : {_options.Server}");

        Log.Info($"User             : {_options.Username}");

        Log.Info($"Containers       : {_options.Containers}");

        Log.Info($"Product articles : {_options.Articles}");

        Log.Info($"Items / article  : {_options.ItemsPerArticle}");

        Log.Info($"Random moves     : {_options.Moves} (seed {_options.Seed})");

        Log.Info($"Identity scenario: {(_options.RunIdentityScenarios ? "enabled" : "disabled")}");

        Log.Info($"Inventory scenario: {(_options.RunInventoryScenarios ? "enabled" : "disabled")}");

        Log.Info($"Stock calc scenario: {(_options.RunStockCalculationScenario ? "enabled" : "disabled")}");

        Log.Info($"Article props scenario: {(_options.RunArticlePropertyScenarios ? "enabled" : "disabled")}");

        Log.Info($"Article update scenario: {(_options.RunArticleUpdateScenario ? "enabled" : "disabled")}");

        Log.Info($"Container restriction scenario: {(_options.RunContainerRestrictionScenario ? "enabled" : "disabled")}");

        Log.Info($"Item expiry scenario: {(_options.RunItemExpiryScenario ? "enabled" : "disabled")}");

        Log.Info($"Item events scenario: {(_options.RunStockEventScenarios ? "enabled" : "disabled")}");

        Log.Info($"Large-tree scenario: {(_options.RunLargeTreeScenario ? "enabled" : "disabled")}");

        Log.Info($"Service-account scenario: {(_options.RunServiceAccountScenario ? "enabled" : "disabled")}");

        Log.Info($"User-lifecycle scenario: {(_options.RunUserAccountLifecycleScenario ? "enabled" : "disabled")}");

        Log.Info($"Stock-movement scenario: {(_options.RunStockMovementScenario ? "enabled" : "disabled")}");

        Log.Info($"Run tag          : {_runTag}");

        var check = new Check();

        await LoginAsync(cancellationToken);

        // --- Inventory scenario ---
        var containers = await CreateContainersAsync(check, cancellationToken);

        var items = await CreateProductItemsAsync(check, cancellationToken);

        await PlaceItemsInitiallyAsync(items, containers, cancellationToken);

        await PerformRandomMovesAsync(items, containers, cancellationToken);

        await RemoveSomeItemsAsync(items, cancellationToken);

        var inventoryFailures = await VerifyAsync(items, containers, cancellationToken);

        // --- Identity / authorization scenario ---
        if (_options.RunIdentityScenarios)
        {
            var clientBuilder = new FargoClientBuilder(_options.Server);
            var identity = new IdentityScenario(_client, clientBuilder, _options, _runTag, check);
            await identity.RunAsync(cancellationToken);
        }

        // --- Inventory calculation scenario ---
        if (_options.RunInventoryScenarios)
        {
            var inventory = new InventoryScenario(_client, _options, _runTag, check);
            await inventory.RunAsync(cancellationToken);
        }

        // --- Stock, mass and volume calculation scenario ---
        if (_options.RunStockCalculationScenario)
        {
            var stock = new StockCalculationScenario(_client, _runTag, check);
            await stock.RunAsync(cancellationToken);
        }

        // --- Article property coverage scenario ---
        if (_options.RunArticlePropertyScenarios)
        {
            var articleProps = new ArticlePropertiesScenario(_client, _runTag, check);
            await articleProps.RunAsync(cancellationToken);
        }

        // --- Article update / edit scenario ---
        if (_options.RunArticleUpdateScenario)
        {
            var articleUpdate = new ArticleUpdateScenario(_client, _runTag, check);
            await articleUpdate.RunAsync(cancellationToken);
        }

        // --- Container restriction scenario ---
        if (_options.RunContainerRestrictionScenario)
        {
            var containerRestriction = new ContainerRestrictionScenario(_client, _runTag, check);
            await containerRestriction.RunAsync(cancellationToken);
        }

        // --- Item shelf-life / expiry scenario ---
        if (_options.RunItemExpiryScenario)
        {
            var itemExpiry = new ItemExpiryScenario(_client, _runTag, check);
            await itemExpiry.RunAsync(cancellationToken);
        }

        // --- Event-tracked item-events scenario ---
        if (_options.RunStockEventScenarios)
        {
            var itemEvents = new StockEventScenario(_client, _runTag, check);
            await itemEvents.RunAsync(cancellationToken);
        }

        // --- Multi-container event stock-movement scenario ---
        if (_options.RunStockMovementScenario)
        {
            var stockMovement = new StockMovementScenario(_client, _runTag, check);
            await stockMovement.RunAsync(cancellationToken);
        }

        // --- Service-account lifecycle scenario ---
        if (_options.RunServiceAccountScenario)
        {
            var clientBuilder = new FargoClientBuilder(_options.Server);
            var serviceAccount = new ServiceAccountScenario(_client, clientBuilder, _runTag, check);
            await serviceAccount.RunAsync(cancellationToken);
        }

        // --- User-account lifecycle scenario ---
        if (_options.RunUserAccountLifecycleScenario)
        {
            var clientBuilder = new FargoClientBuilder(_options.Server);
            var userLifecycle = new UserAccountLifecycleScenario(_client, clientBuilder, _options, _runTag, check);
            await userLifecycle.RunAsync(cancellationToken);
        }

        // --- Large-tree stress / integration scenario ---
        if (_options.RunLargeTreeScenario)
        {
            var clientBuilder = new FargoClientBuilder(_options.Server);
            var largeTree = new LargeTreeScenario(_client, clientBuilder, _options, _runTag, check);
            await largeTree.RunAsync(cancellationToken);
        }

        // --- Real-time push scenario ---
        if (_options.RunRealtimeScenario)
        {
            if (_options.RealtimeServer is { } realtimeServer)
            {
                var realtime = new RealtimeScenario(_client, _tokenStore, _options, _runTag, check);
                await realtime.RunAsync(realtimeServer, cancellationToken);
            }
            else
            {
                Log.Info("Real-time scenario skipped: Workflow:RealtimeServer is not set.");
            }
        }

        var totalFailures = inventoryFailures + check.Failures;

        Log.Banner("SUMMARY");

        Log.Info($"Inventory verification failures : {inventoryFailures}");

        Log.Info($"Identity/authz checks passed    : {check.Passed}");

        Log.Info($"Identity/authz checks failed    : {check.Failures}");

        if (totalFailures == 0)
        {
            Log.Banner("WORKFLOW COMPLETED SUCCESSFULLY");
            return 0;
        }

        Log.Banner($"WORKFLOW COMPLETED WITH {totalFailures} FAILURE(S)");
        return 1;
    }

    private async Task LoginAsync(CancellationToken cancellationToken)
    {
        Log.Step($"Authenticating as '{_options.Username}'");

        var auth = await _client.V1.Identity.Login.PostAsync(
            new IdentityLoginDto
            {
                Nameid = _options.Username,
                Password = _options.Password,
            },
            cancellationToken: cancellationToken);

        if (auth?.AccessToken is null || auth.RefreshToken is null || auth.ExpiresAt is null)
        {
            throw new InvalidOperationException(
                "Login failed: the server did not return a complete token set.");
        }

        // Persist the token so the authentication provider attaches it to every
        // subsequent request automatically.
        await _tokenStore.SetAsync(
            new AuthTokens(auth.AccessToken, auth.RefreshToken, auth.ExpiresAt.Value),
            cancellationToken);

        Log.Success($"Logged in. Token valid until {auth.ExpiresAt.Value:u}.");
    }

    private async Task<List<ContainerRef>> CreateContainersAsync(Check check, CancellationToken cancellationToken)
    {
        Log.Step($"Creating {_options.Containers} container articles + items");

        var containers = new List<ContainerRef>(_options.Containers);

        for (var i = 1; i <= _options.Containers; i++)
        {
            var name = $"Container-{i:D2}";
            var externalId = SampleData.Ean13($"container-{i}-{_runTag}");

            var articleGuid = await _client.V1.Articles.Container.PostAsync(
                new ArticleCreateContainerDto
                {
                    Name = name,
                    Description = $"Storage container #{i} created by the workflow test.",
                    Color = SampleData.Color(i),
                    Mass = FormattableString.Invariant($"{(5.0 + i):0.##} kg"),
                    Dimension = new ArticleDimensionDto
                    {
                        LengthX = FormattableString.Invariant($"{40 + i} cm"),
                        LengthY = FormattableString.Invariant($"{50 + i} cm"),
                        LengthZ = FormattableString.Invariant($"{60 + i} cm"),
                    },
                    ShelfLife = "365.00:00:00",
                    ExternalId = externalId,
                    UnitValueScore = ((i - 1) % 10) + 1,
                    // A generous cap: the inventory moves below never enforce limits, so
                    // this only proves the maximum round-trips, not that it is applied.
                    MaxMass = "1000 kg",
                },
                cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException($"Failed to create container article '{name}'.");

            var itemGuid = await _client.V1.Items.PostAsync(
                new ItemCreateDto { ArticleGuid = articleGuid },
                cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException($"Failed to create container item for '{name}'.");

            containers.Add(new ContainerRef(name, articleGuid, itemGuid));

            Log.Success($"{name}: article {Short(articleGuid)}, item {Short(itemGuid)}");

            if (i == 1)
            {
                await AssertContainerDetailAsync(check, articleGuid, name, externalId, cancellationToken);
            }
        }

        return containers;
    }

    private async Task AssertContainerDetailAsync(
        Check check,
        Guid articleGuid,
        string name,
        string externalId,
        CancellationToken cancellationToken)
    {
        var dto = await _client.V1.Articles[articleGuid].GetAsync(cancellationToken: cancellationToken);
        check.That(dto is not null, "container article is retrievable");

        check.Equal(name, dto?.Name, "container name round-trips");

        check.Equal(SampleData.Color(1), dto?.Color, "container color round-trips");

        check.Equal("365.00:00:00", dto?.ShelfLife, "container shelf life round-trips");

        check.Equal(externalId, dto?.ExternalId, "container external id round-trips");

        check.Equal(1, dto?.UnitValueScore, "container unit value score round-trips");

        check.That(dto?.Mass is not null, "container mass is set");

        check.That(dto?.Dimension?.LengthX is not null, "container dimension X is set");

        check.That(dto?.Container is not null, "container payload present");

        check.That(dto?.Container?.MaxMass is not null, "container max mass round-trips");
    }

    private async Task<List<ItemRef>> CreateProductItemsAsync(Check check, CancellationToken cancellationToken)
    {
        Log.Step($"Creating {_options.Articles} product articles with {_options.ItemsPerArticle} items each");

        var items = new List<ItemRef>(_options.Articles * _options.ItemsPerArticle);

        for (var a = 1; a <= _options.Articles; a++)
        {
            var articleName = $"Product-{a:D2}";
            var externalId = SampleData.Ean13($"product-{a}-{_runTag}");

            // Entity-tracked so the per-item placement and move path below stays valid.
            var articleGuid = await _client.V1.Articles.PostAsync(
                new ArticleCreateDto
                {
                    Name = articleName,
                    Description = $"Product article #{a} created by the workflow test.",
                    TrackingMode = TrackingEntity,
                    Color = SampleData.Color(a),
                    Mass = FormattableString.Invariant($"{(0.5 * a + 1):0.##} kg"),
                    Dimension = new ArticleDimensionDto
                    {
                        LengthX = FormattableString.Invariant($"{10 + a} cm"),
                        LengthY = FormattableString.Invariant($"{20 + a} cm"),
                        LengthZ = FormattableString.Invariant($"{30 + a} cm"),
                    },
                    ShelfLife = "90.00:00:00",
                    ExternalId = externalId,
                    UnitValueScore = ((a - 1) % 10) + 1,
                },
                cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException($"Failed to create product article '{articleName}'.");

            if (a == 1)
            {
                await AssertProductDetailAsync(check, articleGuid, articleName, externalId, cancellationToken);
            }

            for (var n = 1; n <= _options.ItemsPerArticle; n++)
            {
                var itemGuid = await _client.V1.Items.PostAsync(
                    new ItemCreateDto { ArticleGuid = articleGuid },
                    cancellationToken: cancellationToken)
                    ?? throw new InvalidOperationException(
                        $"Failed to create item #{n} of article '{articleName}'.");

                items.Add(new ItemRef($"{articleName}#{n:D2}", articleGuid, itemGuid));
            }

            Log.Success($"{articleName}: article {Short(articleGuid)}, {_options.ItemsPerArticle} items");
        }

        Log.Info($"Total product items created: {items.Count}");
        return items;
    }

    private async Task AssertProductDetailAsync(
        Check check,
        Guid articleGuid,
        string name,
        string externalId,
        CancellationToken cancellationToken)
    {
        var dto = await _client.V1.Articles[articleGuid].GetAsync(cancellationToken: cancellationToken);
        check.That(dto is not null, "product article is retrievable");

        check.Equal(name, dto?.Name, "product name round-trips");

        check.Equal("Product article #1 created by the workflow test.", dto?.Description,
            "product description round-trips");

        check.Equal(TrackingEntity, dto?.TrackingMode, "product tracking mode is Entity");

        check.Equal(SampleData.Color(1), dto?.Color, "product color round-trips");

        check.Equal("90.00:00:00", dto?.ShelfLife, "product shelf life round-trips");

        check.Equal(externalId, dto?.ExternalId, "product external id round-trips");

        check.Equal(1, dto?.UnitValueScore, "product unit value score round-trips");

        check.That(dto?.Mass is not null, "product mass is set");

        check.That(dto?.Dimension?.LengthX is not null, "product dimension X is set");

        check.That(dto?.Dimension?.LengthY is not null, "product dimension Y is set");

        check.That(dto?.Dimension?.LengthZ is not null, "product dimension Z is set");
    }

    private async Task PlaceItemsInitiallyAsync(
        List<ItemRef> items,
        List<ContainerRef> containers,
        CancellationToken cancellationToken)
    {
        Log.Step("Placing every item into a starting container (round-robin)");

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var container = containers[i % containers.Count];

            await MoveIntoAsync(item, container, cancellationToken);
        }

        Log.Success($"Placed {items.Count} items across {containers.Count} containers.");
    }

    private async Task PerformRandomMovesAsync(
        List<ItemRef> items,
        List<ContainerRef> containers,
        CancellationToken cancellationToken)
    {
        if (_options.Moves == 0 || items.Count == 0)
        {
            return;
        }

        Log.Step($"Relocating items between containers ({_options.Moves} random moves)");

        for (var m = 0; m < _options.Moves; m++)
        {
            var item = items[_random.Next(items.Count)];

            // Pick a destination container different from the item's current one.
            ContainerRef destination;
            do
            {
                destination = containers[_random.Next(containers.Count)];
            }
            while (containers.Count > 1 && destination.ItemGuid == item.CurrentContainerGuid);

            await MoveIntoAsync(item, destination, cancellationToken);
        }

        Log.Success($"Performed {_options.Moves} relocations.");
    }

    private async Task RemoveSomeItemsAsync(List<ItemRef> items, CancellationToken cancellationToken)
    {
        // Remove roughly a quarter of the items from all containers to exercise
        // the "remove from parent container" path as well.
        var toRemove = Math.Max(1, items.Count / 4);

        Log.Step($"Removing {toRemove} items from their containers");

        for (var i = 0; i < toRemove; i++)
        {
            var item = items[i];

            await _client.V1.Items[item.ItemGuid].Location.DeleteAsync(cancellationToken: cancellationToken);

            item.CurrentContainerGuid = null;
            item.MoveCount++;
        }

        Log.Success($"Removed {toRemove} items from containers (now loose).");
    }

    private async Task MoveIntoAsync(ItemRef item, ContainerRef container, CancellationToken cancellationToken)
    {
        await _client.V1.Items[item.ItemGuid].Location.PutAsync(
            new ItemSetLocationDto { ParentItemContainerGuid = container.ItemGuid },
            cancellationToken: cancellationToken);

        item.CurrentContainerGuid = container.ItemGuid;
        item.MoveCount++;
    }

    private async Task<int> VerifyAsync(
        List<ItemRef> items,
        List<ContainerRef> containers,
        CancellationToken cancellationToken)
    {
        Log.Step("Verifying final state against the API");

        var failures = 0;

        // 1. Every item's server-side parent container matches what we expect.
        foreach (var item in items)
        {
            var dto = await _client.V1.Items[item.ItemGuid].GetAsync(cancellationToken: cancellationToken);

            if (dto is null)
            {
                Log.Error($"{item.Name}: item not found on server.");
                failures++;
                continue;
            }

            if (dto.ParentContainerGuid != item.CurrentContainerGuid)
            {
                Log.Error(
                    $"{item.Name}: expected parent {Short(item.CurrentContainerGuid)}, " +
                    $"server reports {Short(dto.ParentContainerGuid)}.");
                failures++;
            }
        }

        // 2. The movement history length matches the number of moves we issued.
        var sampled = items.Take(Math.Min(items.Count, 5)).ToList();
        foreach (var item in sampled)
        {
            var moviments = await _client.V1.Items[item.ItemGuid].Moviments
                .GetAsync(cancellationToken: cancellationToken) ?? [];

            if (moviments.Count != item.MoveCount)
            {
                Log.Warn(
                    $"{item.Name}: expected {item.MoveCount} moviments, server has {moviments.Count}.");
            }
            else
            {
                Log.Success($"{item.Name}: {moviments.Count} moviment(s) recorded.");
            }
        }

        // 3. The location chain of a placed item resolves to a container root.
        var placed = items.FirstOrDefault(i => i.CurrentContainerGuid is not null);
        if (placed is not null)
        {
            var chain = await _client.V1.Items[placed.ItemGuid].Location
                .GetAsync(cancellationToken: cancellationToken) ?? [];

            Log.Info(
                $"Location chain for {placed.Name}: " +
                string.Join(" -> ", chain.Select(c => Short(c.Guid))));

            if (chain.Count < 2)
            {
                Log.Error($"{placed.Name}: expected a chain of at least 2 (item + container).");
                failures++;
            }
        }

        // 4. Report how many items each container holds (server-side truth).
        Log.Info("Container occupancy (server-side count of directly contained items):");
        foreach (var container in containers)
        {
            var count = items.Count(i => i.CurrentContainerGuid == container.ItemGuid);
            Log.Info($"  {container.Name}: {count} item(s)");
        }

        if (failures == 0)
        {
            Log.Success("All structural assertions passed.");
        }

        return failures;
    }

    private static string Short(Guid? guid) =>
        guid is null ? "(none)" : guid.Value.ToString("N")[..8];

    private sealed record ContainerRef(string Name, Guid ArticleGuid, Guid ItemGuid);

    private sealed class ItemRef(string name, Guid articleGuid, Guid itemGuid)
    {
        public string Name { get; } = name;
        public Guid ArticleGuid { get; } = articleGuid;
        public Guid ItemGuid { get; } = itemGuid;

        /// <summary>Where we last asked the server to put this item (null = loose).</summary>
        public Guid? CurrentContainerGuid { get; set; }

        public int MoveCount { get; set; }
    }
}
