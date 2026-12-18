using Fargo.Application.Common.Exceptions;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;

namespace Fargo.Application.Exceptions.Items;

/// <summary>
/// An assembly or disassembly of an article that is neither a kit nor a pack.
/// </summary>
public sealed class AssemblyNotKitOrPackFargoApplicationException(Guid articleGuid, ArticleType articleType)
    : FargoApplicationException(
        FargoErrorCodes.AssemblyNotKitOrPack,
        $"Article '{articleGuid}' is {articleType}: only a kit or a pack can be assembled or disassembled.",
        FargoErrorType.InvalidOperation)
{
    public Guid ArticleGuid { get; } = articleGuid;

    public ArticleType ArticleType { get; } = articleType;
}
