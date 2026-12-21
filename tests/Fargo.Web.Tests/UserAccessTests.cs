using Fargo.Web.Authentication;

namespace Fargo.Web.Tests;

public class UserAccessTests
{
    [Fact]
    public void CanReadArticles_ShouldFollowTheReadArticlePermission()
    {
        var with = new UserAccess(new HashSet<int> { FargoPermissions.ReadArticle }, new HashSet<Guid>());
        var without = new UserAccess(new HashSet<int> { 1, 2 }, new HashSet<Guid>());

        Assert.True(with.CanReadArticles);
        Assert.False(without.CanReadArticles);
        Assert.False(UserAccess.None.CanReadArticles);
    }

    [Fact]
    public void ReadArticlePermission_ShouldMatchTheApiContract()
    {
        // ActionType.ReadArticle is 6 in the API contract.
        Assert.Equal(6, FargoPermissions.ReadArticle);
    }

    [Fact]
    public void ArticleEditPermissions_ShouldFollowTheirNumbers()
    {
        var fieldsOnly = new UserAccess(new HashSet<int> { FargoPermissions.EditArticle }, new HashSet<Guid>());
        var activateOnly = new UserAccess(new HashSet<int> { FargoPermissions.ActivateArticle }, new HashSet<Guid>());

        Assert.True(fieldsOnly.CanEditArticles);
        Assert.False(fieldsOnly.CanActivateArticles);
        Assert.True(fieldsOnly.CanEditAnyArticlePart);
        Assert.True(activateOnly.CanActivateArticles);
        Assert.False(activateOnly.CanEditAnyArticlePart);
        Assert.False(UserAccess.None.CanEditAnyArticlePart);
    }

    [Fact]
    public void ArticleEditPermissionNumbers_ShouldMatchTheApiContract()
    {
        Assert.Equal(2, FargoPermissions.EditArticle);
        Assert.Equal(5, FargoPermissions.ChangeArticlePartitions);
        Assert.Equal(4, FargoPermissions.ActivateArticle);
        Assert.Equal(605, FargoPermissions.ReadPartition);
    }

    [Fact]
    public void PartitionPermissions_ShouldFollowTheirNumbers()
    {
        var all = new UserAccess(new HashSet<int> { 601, 603, 602, 604, 605 }, new HashSet<Guid>());
        var moveOnly = new UserAccess(new HashSet<int> { FargoPermissions.ChangePartitionParent }, new HashSet<Guid>());

        Assert.True(all.CanCreatePartitions && all.CanDeletePartitions && all.CanEditPartitions && all.CanMovePartitions && all.CanReadPartitions);
        Assert.True(moveOnly.CanEditAnyPartitionPart);
        Assert.False(moveOnly.CanEditPartitions);
        Assert.False(UserAccess.None.CanEditAnyPartitionPart);
        Assert.True(new UserAccess(new HashSet<int> { 3 }, new HashSet<Guid>()).CanDeleteArticles);
        Assert.False(UserAccess.None.CanDeleteArticles);
    }
}
