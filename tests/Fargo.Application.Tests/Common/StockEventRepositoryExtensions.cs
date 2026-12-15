using Fargo.Core.Events;
using NSubstitute;

namespace Fargo.Application.Tests.Common;

public static class StockEventRepositoryExtensions
{
    /// <summary>
    /// The events passed to <see cref="IStockEventRepository.Add"/>, in call order.
    /// </summary>
    public static IReadOnlyList<StockEvent> AddedEvents(this IStockEventRepository repository)
        => [.. repository.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IStockEventRepository.Add))
            .Select(call => (StockEvent)call.GetArguments()[0]!)];
}
