using Fargo.Web.Chat;

namespace Fargo.Web.Tests;

public class ChatToolPolicyTests
{
    [Theory]
    [InlineData("fargo_articles_list", true)]
    [InlineData("fargo_items_get", true)]
    [InlineData("fargo_items_get_location", true)]
    [InlineData("fargo_auditlogs_list", true)]
    [InlineData("fargo_articles_create", false)]
    [InlineData("fargo_items_move", false)]
    [InlineData("fargo_users_set_partitions", false)]
    [InlineData("fargo_items_remove_from_container", false)]
    public void IsReadOnly_RecognisesReadTools(string name, bool expected)
        => Assert.Equal(expected, ChatToolPolicy.IsReadOnly(name));

    [Fact]
    public void IsAllowed_WithholdsWriteTools_UnlessWritesAreEnabled()
    {
        string[] allow = ["fargo_articles_create"];

        Assert.False(ChatToolPolicy.IsAllowed("fargo_articles_create", allow, allowWriteTools: false));
        Assert.True(ChatToolPolicy.IsAllowed("fargo_articles_create", allow, allowWriteTools: true));
    }

    [Fact]
    public void IsAllowed_RequiresTheAllowList()
    {
        Assert.False(ChatToolPolicy.IsAllowed("fargo_articles_list", ["something_else"], allowWriteTools: false));
        Assert.True(ChatToolPolicy.IsAllowed("fargo_articles_list", ["fargo_articles_list"], allowWriteTools: false));
    }
}
