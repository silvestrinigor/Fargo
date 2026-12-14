using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Commands.Stock;
using Fargo.Application.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.Inbox;

public static class InboxServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the processor and the message types of the first release. Only the inbox worker applies messages,
        /// but the purge command runs in the maintenance host, so this is part of <c>AddFargoApplication</c>.
        /// </summary>
        public IServiceCollection AddFargoInboxApplication()
        {
            services.AddScoped<InboxExecutionContext>();

            services.AddScoped<InboxMessageRegistry>();

            services.AddScoped<InboxMessageProcessor>();

            services
            .AddInboxMessage<InboxStockEventPayload>(
                InboxMessageTypes.ArticleItemEventCreated,
                sp => new StockIncreaseInboxHandler<StockAddCommand>(
                    sp.GetRequiredService<ICommandHandler<StockAddCommand, Guid>>(), (dto, key) => new StockAddCommand(dto, key)))
            .AddInboxMessage<InboxStockEventPayload>(
                InboxMessageTypes.ArticleItemEventMoved,
                sp => new StockMoveInboxHandler(sp.GetRequiredService<ICommandHandler<StockMoveCommand, Guid>>()))
            .AddInboxMessage<InboxStockEventPayload>(
                InboxMessageTypes.ArticleItemEventDeleted,
                sp => new StockDecreaseInboxHandler<StockRemoveCommand>(
                    sp.GetRequiredService<ICommandHandler<StockRemoveCommand, Guid>>(), (dto, key) => new StockRemoveCommand(dto, key)))
            .AddInboxMessage<InboxStockEventPayload>(
                InboxMessageTypes.ArticleItemEventLost,
                sp => new StockDecreaseInboxHandler<StockMarkLostCommand>(
                    sp.GetRequiredService<ICommandHandler<StockMarkLostCommand, Guid>>(), (dto, key) => new StockMarkLostCommand(dto, key)))
            .AddInboxMessage<InboxStockEventPayload>(
                InboxMessageTypes.ArticleItemEventFound,
                sp => new StockIncreaseInboxHandler<StockMarkFoundCommand>(
                    sp.GetRequiredService<ICommandHandler<StockMarkFoundCommand, Guid>>(), (dto, key) => new StockMarkFoundCommand(dto, key)))
            .AddInboxMessage<InboxItemLostPayload>(
                InboxMessageTypes.ItemLost,
                sp => new ItemLostInboxHandler(sp.GetRequiredService<ICommandHandler<ItemSetLostCommand>>()))
            .AddInboxMessage<InboxItemFoundPayload>(
                InboxMessageTypes.ItemFound,
                sp => new ItemFoundInboxHandler(sp.GetRequiredService<ICommandHandler<ItemSetLostCommand>>()));

            return services.AddFargoCommandHandler<PurgeProcessedInboxCommand, int, PurgeProcessedInboxCommandHandler>();
        }

        /// <summary>
        /// Adds a message type. The handler is built per message, from the scope that applies it.
        /// </summary>
        public IServiceCollection AddInboxMessage<TPayload>(
            string messageType,
            Func<IServiceProvider, IInboxMessageHandler<TPayload>> handlerFactory)
        {
            services.AddSingleton<InboxMessageRoute>(new InboxMessageRoute<TPayload>(messageType, handlerFactory));

            return services;
        }
    }
}
