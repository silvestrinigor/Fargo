namespace Fargo.Core.Events;

public interface IContainerEventRepository
{
    void Add(ContainerEvent entityEvent);
}