namespace Fargo.Core.Events;

public interface IUserEventRepository
{
    void Add(UserEvent entityEvent);
}
