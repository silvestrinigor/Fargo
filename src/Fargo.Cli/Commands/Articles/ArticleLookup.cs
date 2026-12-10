using Fargo.Client;
using Fargo.Client.Models;

namespace Fargo.Cli.Commands.Articles;

/// <summary>
/// Finds the article with an external id. External ids are unique, so the list filtered by one holds at most
/// one article.
/// </summary>
internal static class ArticleLookup
{
    public static async Task<ArticleDto?> FindByExternalIdAsync(
        FargoApiClient client,
        string externalId,
        CancellationToken cancellationToken)
    {
        var result = await client.V1.Articles.GetAsync(
            request => request.QueryParameters.ExternalId = externalId,
            cancellationToken);

        return result?.Items?.FirstOrDefault();
    }
}