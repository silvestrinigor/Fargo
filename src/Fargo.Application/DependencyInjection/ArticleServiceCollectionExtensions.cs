using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Queries.Articles;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class ArticleServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoArticleApplication() => services
        .AddFargoCommandHandler<ArticleCreateCommand, Guid, ArticleCreateCommandHandler>()
        .AddFargoCommandHandler<ArticleCreateVariationCommand, Guid, ArticleCreateVariationCommandHandler>()
        .AddFargoCommandHandler<ArticleCreatePackCommand, Guid, ArticleCreatePackCommandHandler>()
        .AddFargoCommandHandler<ArticleCreateKitCommand, Guid, ArticleCreateKitCommandHandler>()
        .AddFargoCommandHandler<ArticleCreateContainerCommand, Guid, ArticleCreateContainerCommandHandler>()
        .AddFargoCommandHandler<ArticleUpdateCommand, ArticleUpdateCommandHandler>()
        .AddFargoCommandHandler<ArticleSetActiveCommand, ArticleSetActiveCommandHandler>()
        .AddFargoCommandHandler<ArticleSetPartitionsCommand, ArticleSetPartitionsCommandHandler>()
        .AddFargoCommandHandler<ArticleDeleteCommand, ArticleDeleteCommandHandler>()
        .AddFargoQueryHandler<ArticleByGuidQuery, ArticleDto?, ArticleQueryHandler>()
        .AddFargoQueryHandler<ArticleByExternalIdQuery, ArticleDto?, ArticleQueryHandler>()
        .AddFargoQueryHandler<ArticlesQuery, PagedResult<ArticleSummaryDto>, ArticlesQueryHandler>()
        .AddFargoQueryHandler<ArticleEventsQuery, PagedResult<ArticleEventDto>, ArticleEventsQueryHandler>()
        .AddFargoQueryHandler<ArticleInventoryByGuidQuery, ArticleInventoryDto?, ArticleInventoryQueryHandler>();
    }
}
