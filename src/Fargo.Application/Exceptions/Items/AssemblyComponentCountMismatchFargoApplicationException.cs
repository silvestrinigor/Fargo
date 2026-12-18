using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;

namespace Fargo.Application.Exceptions.Items;

/// <summary>
/// An assembly given a number of items of a component other than the kit needs.
/// </summary>
public sealed class AssemblyComponentCountMismatchFargoApplicationException(Guid componentArticleGuid, int needed, int given)
    : FargoApplicationException(
        FargoErrorCodes.AssemblyComponentCountMismatch,
        $"Component '{componentArticleGuid}' needs {needed} items, but {given} were given.",
        FargoErrorType.InvalidOperation)
{
    public Guid ComponentArticleGuid { get; } = componentArticleGuid;

    public int Needed { get; } = needed;

    public int Given { get; } = given;
}
