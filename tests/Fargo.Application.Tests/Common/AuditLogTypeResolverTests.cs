using Fargo.Application.Abstractions;
using Fargo.Application.Auditing;
using Fargo.Application.Commands.Articles;
using Fargo.Core.Audits;

namespace Fargo.Application.Tests.Common;

public class AuditLogTypeResolverTests
{
    private static IEnumerable<Type> AuditedCommandTypes()
        => typeof(ArticleCreateCommand).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                && typeof(ICommand).IsAssignableFrom(t)
                // Non-audited commands (for example the outbox relay) are
                // registered outside the audited pipeline and carry no mapping.
                && !typeof(INonAuditedCommand).IsAssignableFrom(t));

    [Theory]
    [InlineData(typeof(ArticleCreateCommand), AuditLogType.ArticleCreate)]
    [InlineData(typeof(ArticleUpdateCommand), AuditLogType.ArticleUpdate)]
    [InlineData(typeof(ArticleDeleteCommand), AuditLogType.ArticleDelete)]
    public void Resolve_WhenMappedCommand_ReturnsExpectedType(Type commandType, AuditLogType expected)
    {
        Assert.Equal(expected, AuditLogTypeResolver.Resolve(commandType));
    }

    [Fact]
    public void Resolve_WhenUnmappedType_Throws()
    {
        Assert.Throws<NotSupportedException>(() => AuditLogTypeResolver.Resolve(typeof(UnmappedCommand)));
    }

    [Fact]
    public void Resolve_EveryCommandInApplication_HasAMapping()
    {
        foreach (var commandType in AuditedCommandTypes())
        {
            // Throws NotSupportedException if any command is missing a mapping.
            _ = AuditLogTypeResolver.Resolve(commandType);
        }
    }

    [Fact]
    public void Resolve_EveryCommandHasItsOwnType()
    {
        var resolved = AuditedCommandTypes()
            .Select(t => (Command: t, Type: AuditLogTypeResolver.Resolve(t)))
            .ToList();

        Assert.Empty(resolved
            .GroupBy(r => r.Type)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(r => r.Command.Name))}"));
    }

    [Fact]
    public void Resolve_EveryTypeIsNamedAfterItsCommand()
    {
        foreach (var commandType in AuditedCommandTypes())
        {
            Assert.Equal(commandType.Name.Replace("Command", string.Empty), AuditLogTypeResolver.Resolve(commandType).ToString());
        }
    }

    [Fact]
    public void EveryType_ExceptLegacy_BelongsToAnAuditedCommand()
    {
        var resolved = AuditedCommandTypes().Select(AuditLogTypeResolver.Resolve).ToHashSet();

        var orphans = Enum.GetValues<AuditLogType>()
            .Where(t => t != AuditLogType.Legacy && !resolved.Contains(t))
            .ToList();

        Assert.Empty(orphans);
    }

    private sealed record UnmappedCommand : ICommand;
}
