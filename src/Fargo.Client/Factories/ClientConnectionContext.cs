namespace Fargo.Client.Factories;

/// <summary>
/// Holds a per-process override of the API address the client connects to. It applies when set before the first
/// request, so a consumer can point the client at a different server for a single run.
/// </summary>
public sealed class ClientConnectionContext
{
    /// <summary>
    /// Replaces the API address given to <c>AddFargo</c>.
    /// </summary>
    public Uri? ApiAddressOverride { get; set; }
}
