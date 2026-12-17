using Fargo.Application.Commands.Items;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Queries.Containers;
using Fargo.Application.Queries.Items;
using Fargo.Application.Queries.Stock;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class ItemServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoItemApplication() => services
        .AddFargoCommandHandler<ItemCreateCommand, Guid, ItemCreateCommandHandler>()
        .AddFargoCommandHandler<ItemAssembleCommand, Guid, ItemAssembleCommandHandler>()
        .AddFargoCommandHandler<ItemDisassembleCommand, IReadOnlyList<Guid>, ItemDisassembleCommandHandler>()
        .AddFargoCommandHandler<ItemSetPartitionsCommand, ItemSetPartitionsCommandHandler>()
        .AddFargoCommandHandler<ItemSetLocationCommand, ItemSetLocationCommandHandler>()
        .AddFargoCommandHandler<ItemSetLostCommand, ItemSetLostCommandHandler>()
        .AddFargoCommandHandler<ItemSetFixedCommand, ItemSetFixedCommandHandler>()
        .AddFargoCommandHandler<ItemUpdateCommand, ItemUpdateCommandHandler>()
        .AddFargoCommandHandler<ItemExpireBatchCommand, int, ItemExpireBatchCommandHandler>()
        .AddFargoCommandHandler<ItemRemoveFromContainerCommand, ItemRemoveFromContainerCommandHandler>()
        .AddFargoCommandHandler<ItemDeleteCommand, ItemDeleteCommandHandler>()
        .AddFargoCommandHandler<StockAddCommand, Guid, StockAddCommandHandler>()
        .AddFargoCommandHandler<StockRemoveCommand, Guid, StockRemoveCommandHandler>()
        .AddFargoCommandHandler<StockMoveCommand, Guid, StockMoveCommandHandler>()
        .AddFargoCommandHandler<StockMarkLostCommand, Guid, StockMarkLostCommandHandler>()
        .AddFargoCommandHandler<StockMarkFoundCommand, Guid, StockMarkFoundCommandHandler>()
        .AddFargoCommandHandler<StockAssembleCommand, Guid, StockAssembleCommandHandler>()
        .AddFargoCommandHandler<StockDisassembleCommand, Guid, StockDisassembleCommandHandler>()
        .AddFargoQueryHandler<ItemSingleQuery, ItemDto?, ItemSingleQueryHandler>()
        .AddFargoQueryHandler<ItemsQuery, PagedResult<ItemSummaryDto>, ItemsQueryHandler>()
        .AddFargoQueryHandler<ItemLocationQuery, IReadOnlyCollection<ItemDto>, ItemLocationQueryHandler>()
        .AddFargoQueryHandler<ItemMovimentsQuery, IReadOnlyCollection<ItemMovimentDto>?, ItemMovimentsQueryHandler>()
        .AddFargoQueryHandler<ItemContainerInventoryByGuidQuery, IReadOnlyCollection<ItemContainerInventoryDto>?, ItemContainerInventoryQueryHandler>()
        .AddFargoQueryHandler<ItemContainerUsageQuery, ItemContainerUsageDto?, ItemContainerUsageQueryHandler>()
        .AddFargoQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>, ItemEventsQueryHandler>()
        .AddFargoQueryHandler<StockEventsQuery, PagedResult<StockEventDto>, StockEventsQueryHandler>()
        .AddFargoCommandHandler<RecalculateContainerMetricsCommand, int, RecalculateContainerMetricsCommandHandler>()
        .AddFargoCommandHandler<ReconcileContainerMetricsCommand, int, ReconcileContainerMetricsCommandHandler>();
    }
}
