namespace Fargo.Core.Entities.Assemblies;

/// <remarks>
/// Stored in the database and in the <c>assembly_directions</c> reference table, so the values are append-only.
/// </remarks>
public enum AssemblyDirection : short
{
    /// <summary>
    /// Components were consumed to build a kit or pack.
    /// </summary>
    Assemble = 1,

    /// <summary>
    /// A kit or pack was taken apart and its components restored.
    /// </summary>
    Disassemble = 2,
}
