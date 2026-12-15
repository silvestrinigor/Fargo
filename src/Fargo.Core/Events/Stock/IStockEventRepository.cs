namespace Fargo.Core.Events;

public interface IStockEventRepository
{
    void Add(StockEvent stockEvent);
}
