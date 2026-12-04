using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.DependencyInjection;
using Fargo.Core.Events;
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
            .AddInboxMessage(InboxMessageTypes.ArticleItemEventCreated, StockHandler(ArticleItemEventType.Creation))
            .AddInboxMessage(InboxMessageTypes.ArticleItemEventMoved, StockHandler(ArticleItemEventType.Moviment))
            .AddInboxMessage(InboxMessageTypes.ArticleItemEventDeleted, StockHandler(ArticleItemEventType.Deletion))
            .AddInboxMessage(InboxMessageTypes.ArticleItemEventLost, StockHandler(ArticleItemEventType.Lost))
            .AddInboxMessage(InboxMessageTypes.ArticleItemEventFound, StockHandler(ArticleItemEventType.Found))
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

    private static Func<IServiceProvider, IInboxMessageHandler<InboxStockEventPayload>> StockHandler(ArticleItemEventType eventType)
        => sp => new StockEventInboxHandler(sp.GetRequiredService<ICommandHandler<ArticleItemEventCreateCommand, Guid>>(), eventType);
}