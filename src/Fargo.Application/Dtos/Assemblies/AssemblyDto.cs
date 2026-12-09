using Fargo.Core.Entities.Assemblies;
using System.Linq.Expressions;
using UnitsNet;

namespace Fargo.Application.Dtos.Assemblies;

/// <param name="Quantity">Units of the kit or pack assembled or disassembled.</param>
/// <param name="SourceContainerGuid">
/// Where the components were taken from when assembling, or the kit was taken from when disassembling. The container
/// may have been deleted since.
/// </param>
/// <param name="DestinationContainerGuid">
/// Where the kit was placed when assembling, or the components were restored when disassembling. The container may have
/// been deleted since.
/// </param>
public sealed record AssemblyDto(
    Guid Guid,
    AssemblyDirection Direction,
    Guid ArticleGuid,
    Scalar Quantity,
    Guid? SourceContainerGuid,
    Guid? DestinationContainerGuid,
    DateTimeOffset OccurredAt,
    Guid ActorGuid
);

public static class AssemblyDtoMappings
{
    public static readonly Expression<Func<Assembly, AssemblyDto>> Projection = assembly => new AssemblyDto(
        assembly.Guid,
        assembly.Direction,
        assembly.ArticleGuid,
        assembly.Quantity,
        assembly.SourceContainerGuid,
        assembly.DestinationContainerGuid,
        assembly.OccurredAt,
        assembly.ActorGuid);
}
