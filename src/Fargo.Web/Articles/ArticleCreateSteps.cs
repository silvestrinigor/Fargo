namespace Fargo.Web.Articles;

/// <summary>
/// One step of the article create wizard.
/// </summary>
public enum ArticleCreateStep
{
    Type,
    Source,
    Components,
    Details,
    Capacity,
    Allowed,
    Partitions
}

/// <summary>
/// Which steps each article type goes through, and which fields each step holds.
/// </summary>
public static class ArticleCreateSteps
{
    public static IReadOnlyList<ArticleCreateStep> For(int type) => type switch
    {
        ArticleCreateModel.VariationType or ArticleCreateModel.PackType =>
            [ArticleCreateStep.Type, ArticleCreateStep.Source, ArticleCreateStep.Details, ArticleCreateStep.Partitions],
        ArticleCreateModel.KitType =>
            [ArticleCreateStep.Type, ArticleCreateStep.Components, ArticleCreateStep.Details, ArticleCreateStep.Partitions],
        ArticleCreateModel.ContainerType =>
            [ArticleCreateStep.Type, ArticleCreateStep.Details, ArticleCreateStep.Capacity, ArticleCreateStep.Allowed, ArticleCreateStep.Partitions],
        _ =>
            [ArticleCreateStep.Type, ArticleCreateStep.Details, ArticleCreateStep.Partitions]
    };

    /// <summary>The resource key of the step's title in <c>ArticleText.resx</c>.</summary>
    public static string TitleKey(ArticleCreateStep step, int type) => step switch
    {
        ArticleCreateStep.Source => type == ArticleCreateModel.PackType ? "Step_SourcePack" : "Step_SourceVariation",
        _ => $"Step_{step}"
    };

    /// <summary>The model fields a step holds, to validate the step on Next and to open it when one is invalid.</summary>
    public static IReadOnlyList<string> Fields(ArticleCreateStep step) => step switch
    {
        ArticleCreateStep.Source => [nameof(ArticleCreateModel.Source)],
        ArticleCreateStep.Components => [nameof(ArticleCreateModel.KitComponents)],
        ArticleCreateStep.Details =>
        [
            nameof(ArticleCreateModel.Name), nameof(ArticleCreateModel.ExternalId),
            nameof(ArticleCreateModel.TrackingMode), nameof(ArticleCreateModel.PackQuantity)
        ],
        ArticleCreateStep.Capacity => [nameof(ArticleCreateModel.MaxMass), nameof(ArticleCreateModel.MaxVolume)],
        ArticleCreateStep.Allowed => [nameof(ArticleCreateModel.AllowedArticles)],
        ArticleCreateStep.Partitions => [nameof(ArticleCreateModel.Partitions)],
        _ => [nameof(ArticleCreateModel.Type)]
    };
}
