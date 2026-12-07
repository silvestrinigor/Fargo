namespace Fargo.Core.Events;

public interface IArticleEventRepository
{
    void Add(ArticleEvent articleEvent);
}
