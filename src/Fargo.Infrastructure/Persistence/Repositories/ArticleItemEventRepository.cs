using Fargo.Core.Events;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class ArticleItemEventRepository(FargoDbContext context) : IArticleItemEventRepository
{
    public void Add(ArticleItemEvent itemEvent)
    {
        context.ArticleItemEvents.Add(itemEvent);
    }
}
