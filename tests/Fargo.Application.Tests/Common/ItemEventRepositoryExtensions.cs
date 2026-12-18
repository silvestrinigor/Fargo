using Fargo.Core.Events;
using NSubstitute;

namespace Fargo.Application.Tests.Common;

public static class ItemEventRepositoryExtensions
{
    /// <summary>
    /// The events passed to <see cref="IItemEventRepository.Add"/>, in call order.
    /// </summary>
    public static IReadOnlyList<ItemEvent> AddedEvents(this IItemEventRepository repository)
        => [.. repository.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IItemEventRepository.Add))
            .Select(call => (ItemEvent)call.GetArguments()[0]!)];
}
