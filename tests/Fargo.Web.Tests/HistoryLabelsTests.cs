using Fargo.Web.Articles;
using Fargo.Web.Items;
using Fargo.Web.Partitions;
using Fargo.Web.Resources;
using Fargo.Web.ServiceAccounts;
using Fargo.Web.Users;

namespace Fargo.Web.Tests;

public class HistoryLabelsTests
{
    [Theory]
    [InlineData(1, "Created")]
    [InlineData(2, "Edited")]
    [InlineData(3, "Activated")]
    [InlineData(4, "Deactivated")]
    [InlineData(5, "Partitions changed")]
    [InlineData(0, "Changed")]
    [InlineData(99, "Changed")]
    public void Article_ShouldMapEveryKnownValueAndFallBack(int value, string expected)
        => Assert.Equal(expected, ArticleLabels.EventType(Localizers.For<ArticleText>(), value));

    [Theory]
    [InlineData(1, "Created")]
    [InlineData(2, "Edited")]
    [InlineData(3, "Parent changed")]
    [InlineData(99, "Changed")]
    public void Partition_ShouldMapEveryKnownValueAndFallBack(int value, string expected)
        => Assert.Equal(expected, PartitionLabels.EventType(Localizers.For<PartitionText>(), value));

    [Theory]
    [InlineData(1, "Created")]
    [InlineData(5, "Permissions changed")]
    [InlineData(6, "Groups changed")]
    [InlineData(8, "Password reset")]
    [InlineData(9, "Password expiration changed")]
    [InlineData(99, "Changed")]
    public void User_ShouldMapEveryKnownValueAndFallBack(int value, string expected)
        => Assert.Equal(expected, UserLabels.UserEventType(Localizers.For<UserText>(), value));

    [Theory]
    [InlineData(6, "Partitions changed")]
    [InlineData(7, "Parent changed")]
    [InlineData(99, "Changed")]
    public void UserGroup_ShouldMapEveryKnownValueAndFallBack(int value, string expected)
        => Assert.Equal(expected, UserLabels.UserGroupEventType(Localizers.For<UserText>(), value));

    [Theory]
    [InlineData(5, "Permissions changed")]
    [InlineData(6, "Partitions changed")]
    [InlineData(7, "Secret rotated")]
    [InlineData(99, "Changed")]
    public void ServiceAccount_ShouldMapEveryKnownValueAndFallBack(int value, string expected)
        => Assert.Equal(expected, ServiceAccountLabels.EventType(Localizers.For<ServiceAccountText>(), value));

    [Theory]
    [InlineData(1, "Capacity changed")]
    [InlineData(3, "Created")]
    [InlineData(4, "Moved")]
    [InlineData(8, "Consumed")]
    [InlineData(11, "Released")]
    [InlineData(99, "Changed")]
    public void Item_ShouldMapEveryKnownValueAndFallBack(int value, string expected)
        => Assert.Equal(expected, ItemLabels.EventType(Localizers.For<ItemText>(), value));
}
