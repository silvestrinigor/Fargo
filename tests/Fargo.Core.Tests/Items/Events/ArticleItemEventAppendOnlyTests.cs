using Fargo.Core.Events;
using System.Reflection;

namespace Fargo.Core.Tests.Items.Events;

public class ArticleItemEventAppendOnlyTests
{
    [Fact]
    public void Repository_ExposesOnlyAdd()
    {
        var methods = typeof(IArticleItemEventRepository)
            .GetMethods()
            .Select(m => m.Name)
            .ToList();

        Assert.Equal(["Add"], methods);
    }

    [Fact]
    public void ArticleItemEvent_HasNoPublicSetters()
    {
        var publicSetters = typeof(ArticleItemEvent)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.SetMethod is { IsPublic: true }
                        && !p.SetMethod.ReturnParameter.GetRequiredCustomModifiers()
                            .Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit"))
            .Select(p => p.Name)
            .ToList();

        Assert.Empty(publicSetters);
    }
}
