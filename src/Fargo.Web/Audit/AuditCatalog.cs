using Fargo.Web.Authentication;
using Fargo.Web.Resources;
using Microsoft.Extensions.Localization;
using System.Text.RegularExpressions;

namespace Fargo.Web.Audit;

/// <summary>One entry of a metadata catalog: a numeric code and its name.</summary>
public sealed record CatalogItem(int Id, string Name);

/// <summary>
/// The audit-log-type and source-type catalogs, which name the numeric codes an audit log carries. Scoped, so the
/// two lists are read once per circuit and shared by the result list, the filter form and the details dialog.
/// </summary>
/// <remarks>
/// Command types are worded from <c>Resources/AuditText.resx</c> (<c>Command_{Name}</c>, where <c>Name</c> is the
/// API's audit-log-type name, such as <c>UserDelete</c>). A type with no resource entry falls back to its name with
/// spaces inserted, so a command added on the server still reads sensibly before it is translated.
/// </remarks>
public sealed partial class AuditCatalog(CurrentUserApi api, IStringLocalizer<AuditText> text)
{
    [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordBoundary();

    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<CatalogItem>? _types;
    private IReadOnlyList<CatalogItem>? _sources;

    /// <summary>The audit-log types, ordered by name; empty until <see cref="EnsureLoadedAsync"/> has run.</summary>
    public IReadOnlyList<CatalogItem> Types => _types ?? [];

    /// <summary>The source types, ordered by name; empty until <see cref="EnsureLoadedAsync"/> has run.</summary>
    public IReadOnlyList<CatalogItem> Sources => _sources ?? [];

    public string TypeName(int code) => NameOf(_types, code);

    public string SourceName(int code) => NameOf(_sources, code);

    /// <summary>Reads both catalogs once. Safe to call from several components; later calls do nothing.</summary>
    public async Task EnsureLoadedAsync(CancellationToken cancellationToken = default)
    {
        if (_types is not null && _sources is not null)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken);

        try
        {
            if (_types is not null && _sources is not null)
            {
                return;
            }

            var client = await api.GetClientAsync();

            var types = await client.V1.Metadata.AuditLogTypes.GetAsync(cancellationToken: cancellationToken) ?? [];
            var sources = await client.V1.Metadata.AuditSourceTypes.GetAsync(cancellationToken: cancellationToken) ?? [];

            _types = MapTypes(types);
            _sources = Map(sources);
        }
        finally
        {
            _gate.Release();
        }
    }

    // Command types are worded through AuditText; a type with no entry falls back to its spaced-out name.
    private IReadOnlyList<CatalogItem> MapTypes(IEnumerable<Fargo.Client.Models.CatalogEntryDto> entries)
        => [.. entries
            .Where(e => e.Id.HasValue)
            .Select(e => new CatalogItem(e.Id!.Value, TypeLabel(e.Name, e.Id!.Value)))
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)];

    private string TypeLabel(string? apiName, int code)
    {
        if (string.IsNullOrWhiteSpace(apiName))
        {
            return code.ToString();
        }

        var localized = text[$"Command_{apiName}"];

        return localized.ResourceNotFound ? WordBoundary().Replace(apiName, " ") : localized.Value;
    }

    private static IReadOnlyList<CatalogItem> Map(IEnumerable<Fargo.Client.Models.CatalogEntryDto> entries)
        => [.. entries
            .Where(e => e.Id.HasValue)
            .Select(e => new CatalogItem(e.Id!.Value, string.IsNullOrWhiteSpace(e.Name) ? e.Id!.Value.ToString() : e.Name))
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)];

    // The code itself is the fallback when the catalog is not loaded or has no entry for it.
    private static string NameOf(IReadOnlyList<CatalogItem>? catalog, int code)
        => catalog?.FirstOrDefault(e => e.Id == code)?.Name ?? code.ToString();
}
