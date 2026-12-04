namespace Fargo.Core.Events;

public interface IArticleItemEventRepository
{
    void Add(ArticleItemEvent itemEvent);
}
