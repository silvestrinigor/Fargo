using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Proves container restrictions through the public client: a maximum mass, a
/// maximum volume, and an allowed-articles list with a per-article maximum
/// quantity. A placement within a limit succeeds; exceeding a mass or volume
/// limit is rejected only when the matching enforce flag is set (and allowed
/// through when it is not); placing a disallowed article, or exceeding an
/// allowed article's quantity, is always rejected.
/// </summary>
internal sealed class ContainerRestrictionScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    // Restriction breaches surface as InvalidOperation, which maps to HTTP 400.
    private const int InvalidOperation = 400;

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await VerifyMaxMassAsync(cancellationToken);

        await VerifyMaxVolumeAsync(cancellationToken);

        await VerifyAllowedArticlesAsync(cancellationToken);
    }

    private async Task VerifyMaxMassAsync(CancellationToken cancellationToken)
    {
        Log.Step("Container restriction: a maximum mass is enforced only when the move asks for it");

        // One unit is 10 kg; the container holds at most 25 kg.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("mass-widget"), Mass = "10 kg" },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create mass article.");

        var container = await CreateContainerAsync("mass-crate", maxMass: "25 kg", maxVolume: null, cancellationToken);

        var first = await CreateLooseItemAsync(article, cancellationToken);
        var second = await CreateLooseItemAsync(article, cancellationToken);
        var third = await CreateLooseItemAsync(article, cancellationToken);

        await _check.AllowedAsync(
            "max mass: placing the first unit (10 of 25 kg) is allowed",
            () => MoveAsync(first, container, enforceMaxMass: true, enforceMaxVolume: false, cancellationToken));

        await _check.AllowedAsync(
            "max mass: placing the second unit (20 of 25 kg) is allowed",
            () => MoveAsync(second, container, enforceMaxMass: true, enforceMaxVolume: false, cancellationToken));

        await _check.DeniedAsync(
            "max mass: placing a third unit (30 over 25 kg) is rejected when enforced",
            () => MoveAsync(third, container, enforceMaxMass: true, enforceMaxVolume: false, cancellationToken),
            InvalidOperation);

        await _check.AllowedAsync(
            "max mass: the same over-limit placement succeeds when it is not enforced",
            () => MoveAsync(third, container, enforceMaxMass: false, enforceMaxVolume: false, cancellationToken));
    }

    private async Task VerifyMaxVolumeAsync(CancellationToken cancellationToken)
    {
        Log.Step("Container restriction: a maximum volume is enforced only when the move asks for it");

        // One unit is a 1 m cube = 1 m3; the container holds at most 1.5 m3.
        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("volume-widget"),
                Dimension = new ArticleDimensionDto { LengthX = "1 m", LengthY = "1 m", LengthZ = "1 m" },
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create volume article.");

        var container = await CreateContainerAsync("volume-crate", maxMass: null, maxVolume: "1.5 m3", cancellationToken);

        var first = await CreateLooseItemAsync(article, cancellationToken);
        var second = await CreateLooseItemAsync(article, cancellationToken);

        await _check.AllowedAsync(
            "max volume: placing the first unit (1 of 1.5 m3) is allowed",
            () => MoveAsync(first, container, enforceMaxMass: false, enforceMaxVolume: true, cancellationToken));

        await _check.DeniedAsync(
            "max volume: placing a second unit (2 over 1.5 m3) is rejected when enforced",
            () => MoveAsync(second, container, enforceMaxMass: false, enforceMaxVolume: true, cancellationToken),
            InvalidOperation);

        await _check.AllowedAsync(
            "max volume: the same over-limit placement succeeds when it is not enforced",
            () => MoveAsync(second, container, enforceMaxMass: false, enforceMaxVolume: false, cancellationToken));
    }

    private async Task VerifyAllowedArticlesAsync(CancellationToken cancellationToken)
    {
        Log.Step("Container restriction: an allowed-articles list bounds which articles, and how many, go in");

        var allowed = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("allowed-widget") },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create allowed article.");

        var disallowed = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("disallowed-widget") },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create disallowed article.");

        // The container accepts only the allowed article, at most two units of it.
        var containerArticle = await _admin.V1.Articles.Container.PostAsync(
            new ArticleCreateContainerDto
            {
                Name = N("allow-crate"),
                AllowedArticles =
                [
                    new ArticleContainerAllowedArticleDto
                    {
                        ArticleGuid = allowed,
                        MaxQuantity = new ArticleContainerAllowedArticleDto.ArticleContainerAllowedArticleDto_maxQuantity
                        {
                            Double = 2,
                        },
                    },
                ],
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create allow-list container article.");

        var container = await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = containerArticle },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create allow-list container item.");

        var allowed1 = await CreateLooseItemAsync(allowed, cancellationToken);
        var allowed2 = await CreateLooseItemAsync(allowed, cancellationToken);
        var allowed3 = await CreateLooseItemAsync(allowed, cancellationToken);
        var disallowedItem = await CreateLooseItemAsync(disallowed, cancellationToken);

        await _check.AllowedAsync(
            "allow-list: placing the first allowed unit is accepted",
            () => MoveAsync(allowed1, container, enforceMaxMass: false, enforceMaxVolume: false, cancellationToken));

        await _check.AllowedAsync(
            "allow-list: placing the second allowed unit is accepted",
            () => MoveAsync(allowed2, container, enforceMaxMass: false, enforceMaxVolume: false, cancellationToken));

        await _check.DeniedAsync(
            "allow-list: a third allowed unit exceeds the per-article maximum quantity",
            () => MoveAsync(allowed3, container, enforceMaxMass: false, enforceMaxVolume: false, cancellationToken),
            InvalidOperation);

        await _check.DeniedAsync(
            "allow-list: an article that is not on the list is rejected",
            () => MoveAsync(disallowedItem, container, enforceMaxMass: false, enforceMaxVolume: false, cancellationToken),
            InvalidOperation);
    }

    private Task MoveAsync(
        Guid item,
        Guid container,
        bool enforceMaxMass,
        bool enforceMaxVolume,
        CancellationToken cancellationToken)
        => _admin.V1.Items[item].Location.PutAsync(
            new ItemSetLocationDto
            {
                ParentItemContainerGuid = container,
                EnforceMaxMass = enforceMaxMass,
                EnforceMaxVolume = enforceMaxVolume,
            },
            cancellationToken: cancellationToken);

    private async Task<Guid> CreateContainerAsync(
        string baseName,
        string? maxMass,
        string? maxVolume,
        CancellationToken cancellationToken)
    {
        var article = await _admin.V1.Articles.Container.PostAsync(
            new ArticleCreateContainerDto { Name = N(baseName), MaxMass = maxMass, MaxVolume = maxVolume },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container article.");

        return await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Failed to create '{baseName}' container item.");
    }

    private async Task<Guid> CreateLooseItemAsync(Guid article, CancellationToken cancellationToken)
        => await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create item.");

    private string N(string baseName) => $"{baseName}-{_tag}";
}
