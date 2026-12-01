namespace Fargo.Core.Events;

public interface IPartitionEventRepository
{
    void Add(PartitionEvent entityEvent);
}
