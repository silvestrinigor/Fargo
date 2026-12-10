namespace Fargo.Client.Factories;

/// <summary>
/// Holds a per-process override of the API address the client connects to. It applies when set before the first
/// request, which lets callers point the CLI at a different server for a single invocation (e.g. via an
/// <c>--api-server</c> option).
/// </summary>
public sealed class ClientConnectionContext
{
    /// <summary>
    /// Replaces the API address given to <c>AddFargo</c>.
    /// </summary>
    public Uri? ApiAddressOverride { get; set; }
}
