using Fargo.Core.Events;
using System.Reflection;

namespace Fargo.Core.Tests.Items.Events;

public class ItemEventAppendOnlyTests
{
    [Fact]
    public void Repository_ExposesOnlyAdd()
    {
        var methods = typeof(IItemEventRepository)
            .GetMethods()
            .Select(m => m.Name)
            .ToList();

        Assert.Equal(["Add"], methods);
    }

    [Fact]
    public void ItemEvent_HasNoPublicSetters()
    {
        var publicSetters = typeof(ItemEvent)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.SetMethod is { IsPublic: true }
                        && !p.SetMethod.ReturnParameter.GetRequiredCustomModifiers()
                            .Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit"))
            .Select(p => p.Name)
            .ToList();

        Assert.Empty(publicSetters);
    }
}
