using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Verifies item shelf-life behaviour through the public client: an item's
/// <c>ExpiresAt</c> is its production date plus the article's shelf life; an item
/// with no production date, or an article with no shelf life, never expires; and
/// giving both a production date and "produced now" is rejected.
/// </summary>
internal sealed class ItemExpiryScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    private const int InvalidOperation = 400;

    private static readonly TimeSpan ShelfLife = TimeSpan.FromDays(30);

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await VerifyExpiryFromShelfLifeAsync(cancellationToken);

        await VerifyNoExpiryWithoutShelfLifeAsync(cancellationToken);

        await VerifyProductionDateConflictRejectedAsync(cancellationToken);
    }

    private async Task VerifyExpiryFromShelfLifeAsync(CancellationToken cancellationToken)
    {
        Log.Step("Item expiry: an item expires its production date plus the article's shelf life");

        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("perishable"), ShelfLife = "30.00:00:00" },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create perishable article.");

        var producedAt = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var dated = await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article, ProducedAt = producedAt },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create dated item.");

        var datedDto = await _admin.V1.Items[dated].GetAsync(cancellationToken: cancellationToken);
        _check.That(datedDto?.ProducedAt is not null, "expiry: the production date is recorded");

        _check.That(datedDto?.ExpiresAt is not null, "expiry: a dated item of an article with a shelf life expires");

        _check.That(
            datedDto?.ExpiresAt is { } e && Math.Abs((e - (producedAt + ShelfLife)).TotalSeconds) < 1,
            "expiry: ExpiresAt is the production date plus 30 days");

        // Produced now: the server dates it, so it expires about 30 days from now.
        var producedNow = await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article, ProducedNow = true },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create produced-now item.");

        var producedNowDto = await _admin.V1.Items[producedNow].GetAsync(cancellationToken: cancellationToken);
        _check.That(producedNowDto?.ProducedAt is not null, "expiry: produced-now records a production date");

        _check.That(producedNowDto?.ExpiresAt is not null, "expiry: a produced-now item expires");

        // No production date: it never expires, even though the article has a shelf life.
        var undated = await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create undated item.");

        var undatedDto = await _admin.V1.Items[undated].GetAsync(cancellationToken: cancellationToken);
        _check.That(undatedDto?.ProducedAt is null, "expiry: an undated item has no production date");

        _check.That(undatedDto?.ExpiresAt is null, "expiry: an item with no production date never expires");
    }

    private async Task VerifyNoExpiryWithoutShelfLifeAsync(CancellationToken cancellationToken)
    {
        Log.Step("Item expiry: without a shelf life on the article, even a dated item never expires");

        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("non-perishable") },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create non-perishable article.");

        var item = await _admin.V1.Items.PostAsync(
            new ItemCreateDto { ArticleGuid = article, ProducedNow = true },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create item.");

        var dto = await _admin.V1.Items[item].GetAsync(cancellationToken: cancellationToken);
        _check.That(dto?.ProducedAt is not null, "expiry: the production date is still recorded");

        _check.That(dto?.ExpiresAt is null, "expiry: an article with no shelf life yields no expiry");
    }

    private async Task VerifyProductionDateConflictRejectedAsync(CancellationToken cancellationToken)
    {
        Log.Step("Item expiry: a production date and 'produced now' together are rejected");

        var article = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto { Name = N("conflict"), ShelfLife = "10.00:00:00" },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create article.");

        await _check.DeniedAsync(
            "expiry: giving both producedAt and producedNow is rejected",
            () => _admin.V1.Items.PostAsync(
                new ItemCreateDto
                {
                    ArticleGuid = article,
                    ProducedAt = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    ProducedNow = true,
                },
                cancellationToken: cancellationToken),
            InvalidOperation);
    }

    private string N(string baseName) => $"{baseName}-{_tag}";
}
