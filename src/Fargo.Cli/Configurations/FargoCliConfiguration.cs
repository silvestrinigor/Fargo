namespace Fargo.Cli.Configurations;

public sealed class FargoCliConfiguration
{
    public static readonly Uri DefaultApiServer = new("https://localhost:7563");

    /// <summary>
    /// The address of the Fargo API.
    /// </summary>
    public Uri ApiServer { get; set; } = DefaultApiServer;

    /// <summary>
    /// The address of the real-time service. Without it, 'fargo realtime watch' needs --realtime-server.
    /// </summary>
    public Uri? RealtimeServer { get; set; }

    public string? CredentialId { get; set; } = null;
}
