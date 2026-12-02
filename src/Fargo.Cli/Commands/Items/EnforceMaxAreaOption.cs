using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

internal static class EnforceMaxAreaOption
{
    public static Option<bool> Create()
        => new("--enforce-max-area")
        {
            Description = "Reject the request when the destination container would exceed its maximum area, the footprints of what is directly inside it. Off by default: without it the container can end up over its maximum."
        };
}