using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Commands.SupplyOrders;

namespace Fargo.Application.Tests.Idempotency;

public class IdempotentCommandsTests
{
    private static readonly string[] SensitiveFragments = ["password", "secret", "token", "hash"];

    private static IReadOnlyList<Type> IdempotentCommands()
        => [.. typeof(ICommand).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IIdempotentCommand).IsAssignableFrom(t))
            .OrderBy(t => t.Name, StringComparer.Ordinal)];

    [Fact]
    public void OnlyTheCommandsWhoseRetryWouldDoDamage_AreIdempotent()
    {
        // A deliberate list: adding a command here is a decision, not a side effect. These are the ones with no
        // natural guard against a retry: they create stock or physical items, or consume them into a kit.
        Assert.Equal(
            [
                typeof(ItemAssembleCommand),
                typeof(ItemCreateCommand),
                typeof(ItemDisassembleCommand),
                typeof(StockAddCommand),
                typeof(StockAssembleCommand),
                typeof(StockDisassembleCommand),
                typeof(StockMarkFoundCommand),
                typeof(StockMarkLostCommand),
                typeof(StockMoveCommand),
                typeof(StockRemoveCommand),
                typeof(SupplyOrderReceiveCommand),
            ],
            IdempotentCommands());
    }

    [Fact]
    public void EveryIdempotentCommand_IsListedInTheServerDoc()
    {
        // The server idempotency page documents the protected commands; a new one must be added there too.
        var doc = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "server", "idempotency.md"));

        foreach (var command in IdempotentCommands())
        {
            Assert.Contains(command.Name, doc, StringComparison.Ordinal);
        }
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "docs")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Could not find the repository root.");
    }

    [Fact]
    public void NoIdempotentCommand_ReturnsAResponseThatCarriesASecret()
    {
        // The response of an idempotent command is stored to be replayed, so it must never hold a secret.
        foreach (var commandType in IdempotentCommands())
        {
            var responseType = commandType
                .GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>))
                .Select(i => i.GetGenericArguments()[0])
                .SingleOrDefault();

            if (responseType is null)
            {
                continue;
            }

            Assert.Empty(SensitiveMembers(responseType, depth: 0));
        }
    }

    private static IEnumerable<string> SensitiveMembers(Type type, int depth)
    {
        if (depth > 3 || type.IsPrimitive || type == typeof(string) || type == typeof(Guid))
        {
            yield break;
        }

        foreach (var property in type.GetProperties())
        {
            if (SensitiveFragments.Any(f => property.Name.Contains(f, StringComparison.OrdinalIgnoreCase)))
            {
                yield return $"{type.Name}.{property.Name}";
            }

            foreach (var nested in SensitiveMembers(property.PropertyType, depth + 1))
            {
                yield return nested;
            }
        }
    }
}
