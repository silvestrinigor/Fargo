using Fargo.Web.Articles;
using Fargo.Web.Authentication;
using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.Items;

/// <summary>
/// The kinds of stock event a user records against a container for an event-tracked article. Each maps to a
/// <c>V1/stock-events</c> endpoint.
/// </summary>
public enum StockEventKind
{
    Add,
    Remove,
    Move,
    Lost,
    Found
}

/// <summary>
/// Which stock events a user may record, by permission: adding, removing and moving stock need
/// <c>CreateItem</c>; marking stock lost or found needs <c>MarkItemLost</c>.
/// </summary>
public static class StockEventPolicy
{
    public static bool CanRecord(UserAccess access, StockEventKind kind) => kind switch
    {
        StockEventKind.Lost or StockEventKind.Found => access.CanMarkItemsLost,
        _ => access.CanCreateItems
    };

    public static IReadOnlyList<StockEventKind> Available(UserAccess access)
    {
        var kinds = new List<StockEventKind>();

        if (access.CanCreateItems)
        {
            kinds.AddRange([StockEventKind.Add, StockEventKind.Remove, StockEventKind.Move]);
        }

        if (access.CanMarkItemsLost)
        {
            kinds.AddRange([StockEventKind.Lost, StockEventKind.Found]);
        }

        return kinds;
    }

    public static bool CanRecordAny(UserAccess access) => access.CanCreateItems || access.CanMarkItemsLost;
}

/// <summary>
/// What recording a stock event needs: the container it acts on, the event-tracked article, a positive quantity,
/// when it happened, and, for a move, the destination container.
/// </summary>
public sealed class StockEventRecord : IValidatableObject
{
    public StockEventKind Kind { get; set; } = StockEventKind.Add;

    /// <summary>The container the event acts on; the origin for a move.</summary>
    public ContainerChoice? Container { get; set; }

    public ArticlePick? Article { get; set; }

    public double? Quantity { get; set; }

    public bool OccurredNow { get; set; } = true;

    public DateTime? OccurredOn { get; set; }

    /// <summary>The destination container, for a move only.</summary>
    public ContainerChoice? Destination { get; set; }

    /// <summary>Whether to reject the event when it would exceed the container's maximum mass or volume.</summary>
    public bool EnforceLimits { get; set; }

    public bool NeedsDestination => Kind == StockEventKind.Move;

    /// <summary>A removal and a loss only take stock out, so there is no capacity to enforce.</summary>
    public bool AllowsEnforce => Kind is StockEventKind.Add or StockEventKind.Move or StockEventKind.Found;

    /// <summary>The instant to send, or <see langword="null"/> to let the API default it to now.</summary>
    public DateTimeOffset? OccurredAtUtc =>
        OccurredNow ? null : OccurredOn is { } day ? new DateTimeOffset(day.Date, TimeSpan.Zero) : null;

    public bool HasInput => Container is not null || Article is not null || Quantity is not null
        || Destination is not null || !OccurredNow;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Container is null)
        {
            yield return new ValidationResult(ValidationText.StockEventContainerRequired, [nameof(Container)]);
        }

        if (Article is null)
        {
            yield return new ValidationResult(ValidationText.StockEventArticleRequired, [nameof(Article)]);
        }
        else if (Article.TrackingMode != ArticleCreateModel.EventTracking)
        {
            yield return new ValidationResult(ValidationText.StockEventArticleNotEventTracked, [nameof(Article)]);
        }

        if (Quantity is not > 0)
        {
            yield return new ValidationResult(ValidationText.StockEventQuantityPositive, [nameof(Quantity)]);
        }

        if (NeedsDestination && Destination is null)
        {
            yield return new ValidationResult(ValidationText.StockEventDestinationRequired, [nameof(Destination)]);
        }
        else if (NeedsDestination && Destination is { } destination && destination.Guid == Container?.Guid)
        {
            yield return new ValidationResult(ValidationText.StockEventSameContainer, [nameof(Destination)]);
        }

        if (!OccurredNow && OccurredOn is null)
        {
            yield return new ValidationResult(ValidationText.StockEventDateRequired, [nameof(OccurredOn)]);
        }
    }
}

/// <summary>One stock event of a container, as the stock-events topic lists it.</summary>
public sealed record StockEventEntry(
    Guid Guid,
    Guid ArticleGuid,
    int EventType,
    double Quantity,
    int StockEffect,
    DateTimeOffset? OccurredAt,
    Guid? ActorGuid,
    Guid? CorrelationGuid);

public sealed record StockEventPage(IReadOnlyList<StockEventEntry> Entries, int TotalCount, bool HasNextPage);
