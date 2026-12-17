using Fargo.Web.Authentication;
using Fargo.Web.Chat;
using Fargo.Web.Common;

namespace Fargo.Web.Tests;

public class ChatEntityLinksTests
{
    private static readonly Guid Id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void Parse_ShouldSplitTextAndEntities()
    {
        var segments = ChatEntityLinks.Parse($"Found {{{{item:{Id}|Pallet 7}}}} in stock.");

        Assert.Collection(
            segments,
            s => Assert.Equal("Found ", Assert.IsType<TextSegment>(s).Text),
            s =>
            {
                var entity = Assert.IsType<EntitySegment>(s);
                Assert.Equal(EntityKind.Item, entity.Kind);
                Assert.Equal(Id, entity.Guid);
                Assert.Equal("Pallet 7", entity.Name);
            },
            s => Assert.Equal(" in stock.", Assert.IsType<TextSegment>(s).Text));
    }

    [Theory]
    [InlineData("article", EntityKind.Article)]
    [InlineData("item", EntityKind.Item)]
    [InlineData("partition", EntityKind.Partition)]
    [InlineData("user", EntityKind.User)]
    [InlineData("user-group", EntityKind.UserGroup)]
    [InlineData("service-account", EntityKind.ServiceAccount)]
    [InlineData("ARTICLE", EntityKind.Article)]
    public void Parse_ShouldAcceptEveryKind(string kind, EntityKind expected)
    {
        var entity = Assert.IsType<EntitySegment>(Assert.Single(ChatEntityLinks.Parse($"{{{{{kind}:{Id}|Name}}}}")));

        Assert.Equal(expected, entity.Kind);
    }

    [Theory]
    [InlineData("{{item:not-a-guid|Name}}")]
    [InlineData("{{item:00000000-0000-0000-0000-000000000000|Name}}")]
    [InlineData("{{order:11111111-2222-3333-4444-555555555555|Name}}")]
    [InlineData("{{item:11111111-2222-3333-4444-555555555555}}")]
    [InlineData("{{item:11111111-2222-3333-4444-555555555555|}}")]
    [InlineData("{{item:11111111-2222-3333-4444-555555555555|   }}")]
    [InlineData("{{|Name}}")]
    [InlineData("{{}}")]
    public void Parse_ShouldKeepAnInvalidReferenceAsText(string text)
    {
        var segment = Assert.Single(ChatEntityLinks.Parse(text));

        Assert.Equal(text, Assert.IsType<TextSegment>(segment).Text);
    }

    [Fact]
    public void Parse_ShouldFindAReferenceAfterAnInvalidOne()
    {
        var segments = ChatEntityLinks.Parse($"{{{{bad}}}} then {{{{article:{Id}|Bolt}}}}");

        Assert.Equal(2, segments.Count);
        Assert.Equal("{{bad}} then ", Assert.IsType<TextSegment>(segments[0]).Text);
        Assert.IsType<EntitySegment>(segments[1]);
    }

    [Fact]
    public void Parse_ShouldNotTreatANestedOpeningAsPartOfTheName()
    {
        var segments = ChatEntityLinks.Parse($"{{{{item:{Id}|a {{{{b}}}}");

        Assert.DoesNotContain(segments, s => s is EntitySegment);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("javascript:alert(1)")]
    [InlineData("[x](https://evil.example)")]
    public void Parse_ShouldKeepMarkupInTheNameAsData(string name)
    {
        var entity = Assert.IsType<EntitySegment>(Assert.Single(ChatEntityLinks.Parse($"{{{{item:{Id}|{name}}}}}")));

        Assert.Equal(name, entity.Name);
        Assert.Equal($"/items/{Id}", ChatEntityLinks.Route(entity.Kind, entity.Guid));
    }

    [Fact]
    public void Parse_ShouldClampAndFlattenTheName()
    {
        var entity = Assert.IsType<EntitySegment>(
            Assert.Single(ChatEntityLinks.Parse($"{{{{item:{Id}|{new string('a', 200)}\nb}}}}")));

        Assert.True(entity.Name.Length <= 81);
        Assert.DoesNotContain('\n', entity.Name);
    }

    [Theory]
    [InlineData("Look {{")]
    [InlineData("Look {")]
    [InlineData("Look {{item:11111111-2222")]
    [InlineData("Look {{item:11111111-2222-3333-4444-555555555555|Pal")]
    public void Parse_WhileStreaming_ShouldHideAnUnfinishedReference(string text)
    {
        var segment = Assert.Single(ChatEntityLinks.Parse(text, streaming: true));

        Assert.Equal("Look ", Assert.IsType<TextSegment>(segment).Text);
    }

    [Fact]
    public void Parse_WhileStreaming_ShouldGrowIntoALinkWhenTheTokenCompletes()
    {
        var partial = $"See {{{{item:{Id}|Pal";
        var complete = $"{partial}let}}}}";

        Assert.DoesNotContain(ChatEntityLinks.Parse(partial, streaming: true), s => s is EntitySegment);
        Assert.Contains(ChatEntityLinks.Parse(complete, streaming: true), s => s is EntitySegment { Name: "Pallet" });
    }

    [Fact]
    public void Parse_WhenNotStreaming_ShouldShowAnUnfinishedReferenceAsText()
    {
        var segment = Assert.Single(ChatEntityLinks.Parse("Look {{item:"));

        Assert.Equal("Look {{item:", Assert.IsType<TextSegment>(segment).Text);
    }

    [Fact]
    public void Parse_WhileStreaming_ShouldShowALongBraceTailAsText()
    {
        var text = "{{" + new string('x', 400);

        Assert.Equal(text, Assert.IsType<TextSegment>(Assert.Single(ChatEntityLinks.Parse(text, streaming: true))).Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Parse_ShouldReturnNothing_ForEmptyText(string? text)
        => Assert.Empty(ChatEntityLinks.Parse(text));

    [Fact]
    public void Route_ShouldMapEveryKindToItsPage()
    {
        foreach (var kind in Enum.GetValues<EntityKind>())
        {
            var route = ChatEntityLinks.Route(kind, Id);

            Assert.StartsWith("/", route);
            Assert.EndsWith(Id.ToString(), route);
        }

        Assert.Equal($"/user-groups/{Id}", ChatEntityLinks.Route(EntityKind.UserGroup, Id));
        Assert.Equal($"/service-accounts/{Id}", ChatEntityLinks.Route(EntityKind.ServiceAccount, Id));
    }

    [Fact]
    public void CanOpen_ShouldFollowTheReadPermissionOfTheKind()
    {
        var access = new UserAccess(new HashSet<int> { FargoPermissions.ReadItem }, new HashSet<Guid>());

        Assert.True(ChatEntityLinks.CanOpen(access, EntityKind.Item));
        Assert.False(ChatEntityLinks.CanOpen(access, EntityKind.Article));
        Assert.False(ChatEntityLinks.CanOpen(UserAccess.None, EntityKind.Item));
    }
}
