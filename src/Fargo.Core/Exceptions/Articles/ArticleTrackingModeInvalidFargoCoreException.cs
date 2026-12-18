using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;

namespace Fargo.Core.Exceptions.Articles;

/// <summary>
/// A tracking mode value outside <see cref="ArticleTrackingMode"/>.
/// </summary>
public sealed class ArticleTrackingModeInvalidFargoCoreException(ArticleTrackingMode trackingMode)
    : FargoCoreException(
        FargoErrorCodes.ArticleTrackingModeInvalid,
        $"Tracking mode '{(int)trackingMode}' is not valid. Valid values: {string.Join(", ", Enum.GetValues<ArticleTrackingMode>().Select(m => $"{(int)m} ({m})"))}.",
        FargoErrorType.InvalidOperation)
{
    public ArticleTrackingMode TrackingMode { get; } = trackingMode;
}
