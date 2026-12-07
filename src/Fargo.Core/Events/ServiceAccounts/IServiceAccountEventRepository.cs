namespace Fargo.Core.Events;

public interface IServiceAccountEventRepository
{
    void Add(ServiceAccountEvent entityEvent);
}
