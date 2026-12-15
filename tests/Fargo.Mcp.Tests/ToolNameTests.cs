using Fargo.Mcp.Tools;
using ModelContextProtocol.Server;
using System.Reflection;

namespace Fargo.Mcp.Tests;

public class ToolNameTests
{
    private static IEnumerable<string> ToolNames()
        => typeof(ItemTools).Assembly
            .GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name)
            .OfType<string>();

    [Fact]
    public void EveryToolName_IsUnique()
    {
        // Two tools with one name hide each other from the client.
        Assert.Empty(ToolNames().GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public void TheStockTools_AreRegistered()
    {
        Assert.Superset(
            new HashSet<string>
            {
                "fargo_stock_events_add",
                "fargo_stock_events_remove",
                "fargo_stock_events_move",
                "fargo_stock_events_lost",
                "fargo_stock_events_found",
                "fargo_stock_events_assemble",
                "fargo_stock_events_disassemble",
                "fargo_stock_events_list",
                "fargo_item_events_list",
            },
            ToolNames().ToHashSet());
    }
}
