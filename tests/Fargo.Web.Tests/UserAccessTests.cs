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
        // ActionType.ReadArticle is 48 in the API contract.
        Assert.Equal(48, FargoPermissions.ReadArticle);
    }
}