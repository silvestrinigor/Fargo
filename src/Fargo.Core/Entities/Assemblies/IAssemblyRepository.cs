namespace Fargo.Core.Entities.Assemblies;

public interface IAssemblyRepository
{
    /// <remarks>
    /// Not persisted until the unit of work completes.
    /// </remarks>
    void Add(Assembly assembly);
}
