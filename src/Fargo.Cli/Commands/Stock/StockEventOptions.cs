using Fargo.Cli.Commands.Items;
using System.CommandLine;

namespace Fargo.Cli.Commands.Stock;

/// <summary>
/// The options every stock event command shares: the article, the quantity, the instant and the idempotency key.
/// </summary>
internal sealed class StockEventOptions
{
    public Option<Guid?> Article { get; }

    public Option<double?> Quantity { get; }

    public Option<DateTimeOffset?> At { get; }

    public IdempotencyKeyOption IdempotencyKey { get; } = new();

    public StockEventOptions(string articleDescription, string quantityDescription, string atDescription)
    {
        Article = new Option<Guid?>("--article") { Description = articleDescription, Required = true };

        Quantity = new Option<double?>("--quantity") { Description = quantityDescription, Required = true };

        At = new Option<DateTimeOffset?>("--at") { Description = atDescription };
    }

    public static Option<Guid?> Container(string description)
        => new("--container") { Description = description, Required = true };
}
