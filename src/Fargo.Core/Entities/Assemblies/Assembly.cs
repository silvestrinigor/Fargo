using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using UnitsNet;

namespace Fargo.Core.Entities.Assemblies;

/// <summary>
/// One assembly or disassembly operation on a kit or pack article. It groups the stock events the operation recorded:
/// each of them carries this assembly's <see cref="Guid"/> as its operation id. For an event-tracked kit no item ties
/// the events together, so the assembly does.
/// </summary>
/// <remarks>
/// The containers are plain values, not foreign keys, so the assembly keeps naming them after they are deleted. Which
/// container is required depends on the direction and is enforced by the command that creates the assembly.
/// </remarks>
public sealed class Assembly
{
    public Guid Guid { get; private init; } = Guid.NewGuid();

    public AssemblyDirection Direction { get; private init; }

    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; } = null!;

    /// <summary>
    /// Units of the kit or pack assembled or disassembled. A whole number for an entity-tracked article.
    /// </summary>
    public Scalar Quantity { get; private init; }

    /// <summary>
    /// The container the components were taken from when assembling, or the kit was taken from when disassembling.
    /// </summary>
    public Guid? SourceContainerGuid { get; private init; }

    /// <summary>
    /// The container the kit was placed in when assembling, or the components were restored to when disassembling.
    /// </summary>
    public Guid? DestinationContainerGuid { get; private init; }

    public DateTimeOffset OccurredAt { get; private init; }

    public Guid ActorGuid { get; private init; }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private Assembly() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private Assembly(
        AssemblyDirection direction,
        Article article,
        Scalar quantity,
        Guid? sourceContainerGuid,
        Guid? destinationContainerGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        if (article.ArticleType is not (ArticleType.Kit or ArticleType.Pack))
        {
            throw new FargoCoreException(
                $"Only a kit or a pack can be assembled or disassembled; article '{article.Guid}' is {article.ArticleType}.",
                FargoErrorType.InvalidOperation);
        }

        article.ThrowIfInactive("to assemble or disassemble it");

        if (quantity.Value <= 0)
        {
            throw new FargoCoreException(
                "An assembly needs a strictly positive quantity.", FargoErrorType.InvalidOperation);
        }

        if (article.TrackingMode == ArticleTrackingMode.Entity && quantity.Value % 1 != 0)
        {
            throw new FargoCoreException(
                "An entity-tracked kit or pack is assembled in whole units.", FargoErrorType.InvalidOperation);
        }

        Direction = direction;

        Article = article;
        ArticleGuid = article.Guid;

        Quantity = quantity;

        SourceContainerGuid = sourceContainerGuid;
        DestinationContainerGuid = destinationContainerGuid;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    /// <summary>
    /// Records the assembly of <paramref name="quantity"/> units of <paramref name="article"/>, with the components
    /// taken from <paramref name="sourceContainerGuid"/> and the kit placed in <paramref name="destinationContainerGuid"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not an active kit or pack, or the quantity is not a strictly positive whole number for an
    /// entity-tracked article.
    /// </exception>
    public static Assembly NewAssemble(
        Article article,
        Scalar quantity,
        Guid? sourceContainerGuid,
        Guid? destinationContainerGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => new(AssemblyDirection.Assemble, article, quantity, sourceContainerGuid, destinationContainerGuid, occurredAt, actorGuid);

    /// <summary>
    /// Records the disassembly of <paramref name="quantity"/> units of <paramref name="article"/>, with the kit taken
    /// from <paramref name="sourceContainerGuid"/> and the components restored to <paramref name="destinationContainerGuid"/>.
    /// </summary>
    /// <exception cref="FargoCoreException">
    /// The article is not an active kit or pack, or the quantity is not a strictly positive whole number for an
    /// entity-tracked article.
    /// </exception>
    public static Assembly NewDisassemble(
        Article article,
        Scalar quantity,
        Guid? sourceContainerGuid,
        Guid? destinationContainerGuid,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        => new(AssemblyDirection.Disassemble, article, quantity, sourceContainerGuid, destinationContainerGuid, occurredAt, actorGuid);
}
