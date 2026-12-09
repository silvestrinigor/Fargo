using Fargo.Application.Commands.Articles;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Queries.Articles;
using Fargo.Application.Queries.Assemblies;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class ArticleServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddFargoArticleApplication() => services
        .AddFargoCommandHandler<ArticleCreateCommand, Guid, ArticleCreateCommandHandler>()
        .AddFargoCommandHandler<ArticleUpdateCommand, ArticleUpdateCommandHandler>()
        .AddFargoCommandHandler<ArticleSetActiveCommand, ArticleSetActiveCommandHandler>()
        .AddFargoCommandHandler<ArticleSetPartitionsCommand, ArticleSetPartitionsCommandHandler>()
        .AddFargoCommandHandler<ArticleDeleteCommand, ArticleDeleteCommandHandler>()
        .AddFargoCommandHandler<ArticleAssembleCommand, Guid, ArticleAssembleCommandHandler>()
        .AddFargoCommandHandler<ArticleDisassembleCommand, Guid, ArticleDisassembleCommandHandler>()
        .AddFargoQueryHandler<ArticleByGuidQuery, ArticleDto?, ArticleQueryHandler>()
        .AddFargoQueryHandler<ArticleByExternalIdQuery, ArticleDto?, ArticleQueryHandler>()
        .AddFargoQueryHandler<ArticlesQuery, PagedResult<ArticleDto>, ArticlesQueryHandler>()
        .AddFargoQueryHandler<ArticleEventsQuery, PagedResult<ArticleEventDto>, ArticleEventsQueryHandler>()
        .AddFargoQueryHandler<ArticleInventoryByGuidQuery, ArticleInventoryDto?, ArticleInventoryQueryHandler>()
        .AddFargoQueryHandler<AssemblySingleQuery, AssemblyDto?, AssemblySingleQueryHandler>()
        .AddFargoQueryHandler<AssembliesQuery, PagedResult<AssemblyDto>, AssembliesQueryHandler>();
    }
}
