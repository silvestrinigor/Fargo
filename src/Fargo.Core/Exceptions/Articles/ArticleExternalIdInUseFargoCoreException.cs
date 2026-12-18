using Fargo.Core.Common;
using Fargo.Core.Informations;

namespace Fargo.Core.Exceptions.Articles;

/// <summary>
/// An external id that another article already has.
/// </summary>
public sealed class ArticleExternalIdInUseFargoCoreException(ExternalId externalId)
    : FargoCoreException(
        FargoErrorCodes.ArticleExternalIdInUse,
        $"The external id '{externalId}' is already assigned to another article.",
        FargoErrorType.Conflict)
{
    public ExternalId ExternalId { get; } = externalId;
}
