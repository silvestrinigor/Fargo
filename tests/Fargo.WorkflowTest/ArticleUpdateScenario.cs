using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.WorkflowTest;

/// <summary>
/// Edits an article's mutable detail through <c>PATCH /v1/articles/{guid}</c>:
/// first changing every optional value, then clearing the optional values with
/// the <c>Remove*</c> flags, asserting each change round-trips on read-back.
/// Complements <see cref="ArticlePropertiesScenario"/>, which only covers
/// creation.
/// </summary>
internal sealed class ArticleUpdateScenario(
    FargoApiClient admin,
    string runTag,
    Check check)
{
    private const int TrackingEntity = 1;

    private readonly FargoApiClient _admin = admin;
    private readonly string _tag = runTag;
    private readonly Check _check = check;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await VerifyEditThenClearAsync(cancellationToken);
    }

    private async Task VerifyEditThenClearAsync(CancellationToken cancellationToken)
    {
        Log.Step("Article update: editing every mutable property, then clearing the optional ones");

        var guid = await _admin.V1.Articles.PostAsync(
            new ArticleCreateDto
            {
                Name = N("editable-widget"),
                Description = "Before edit.",
                TrackingMode = TrackingEntity,
                Color = SampleData.Color(0),
                Mass = "2 kg",
                Dimension = new ArticleDimensionDto { LengthX = "10 cm", LengthY = "20 cm", LengthZ = "30 cm" },
                ShelfLife = "30.00:00:00",
                ExternalId = SampleData.Ean13($"update-original-{_tag}"),
                UnitValueScore = 3,
            },
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Failed to create article to edit.");

        var newName = N("edited-widget");
        var newColor = SampleData.Color(3);
        var newExternalId = SampleData.Ean13($"update-edited-{_tag}");

        await _admin.V1.Articles[guid].PatchAsync(
            new ArticleUpdateDto
            {
                Name = newName,
                Description = "After edit.",
                Color = newColor,
                Mass = "5 kg",
                Dimension = new ArticleDimensionUpdateDto { LengthX = "15 cm", LengthY = "25 cm", LengthZ = "35 cm" },
                ShelfLife = "60.00:00:00",
                ExternalId = newExternalId,
                UnitValueScore = 8,
            },
            cancellationToken: cancellationToken);

        var edited = await _admin.V1.Articles[guid].GetAsync(cancellationToken: cancellationToken);
        _check.Equal(newName, edited?.Name, "edit: name changed");

        _check.Equal("After edit.", edited?.Description, "edit: description changed");

        _check.Equal(newColor, edited?.Color, "edit: color changed");

        _check.Equal("60.00:00:00", edited?.ShelfLife, "edit: shelf life changed");

        _check.Equal(newExternalId, edited?.ExternalId, "edit: external id changed");

        _check.Equal(8, edited?.UnitValueScore, "edit: unit value score changed");

        _check.That(edited?.Mass is not null, "edit: mass is still set");

        _check.That(edited?.Dimension?.LengthX is not null, "edit: dimension X is still set");

        // The Remove* flags clear the optional values; the name has no such flag,
        // so it stays as last set.
        await _admin.V1.Articles[guid].PatchAsync(
            new ArticleUpdateDto
            {
                RemoveColor = true,
                RemoveMass = true,
                RemoveShelfLife = true,
                RemoveExternalId = true,
                RemoveUnitValueScore = true,
                Dimension = new ArticleDimensionUpdateDto
                {
                    RemoveLengthX = true,
                    RemoveLengthY = true,
                    RemoveLengthZ = true,
                },
            },
            cancellationToken: cancellationToken);

        var cleared = await _admin.V1.Articles[guid].GetAsync(cancellationToken: cancellationToken);
        _check.That(cleared?.Color is null, "clear: color removed");

        _check.That(cleared?.Mass is null, "clear: mass removed");

        _check.That(cleared?.ShelfLife is null, "clear: shelf life removed");

        _check.That(cleared?.ExternalId is null, "clear: external id removed");

        _check.That(cleared?.UnitValueScore is null, "clear: unit value score removed");

        _check.That(cleared?.Dimension?.LengthX is null, "clear: dimension X removed");

        _check.Equal(newName, cleared?.Name, "clear: name is left unchanged");
    }

    private string N(string baseName) => $"{baseName}-{_tag}";
}
