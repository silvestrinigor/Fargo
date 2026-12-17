namespace Fargo.Web.Chat;

/// <summary>The outcome of a content safety check.</summary>
public readonly record struct SafetyVerdict(bool Allowed, string? Category)
{
    public static readonly SafetyVerdict Ok = new(true, null);

    public static SafetyVerdict Blocked(string category) => new(false, category);
}

/// <summary>
/// Screens text for unsafe or inappropriate content, before it reaches the model and before a reply is shown.
/// </summary>
/// <remarks>
/// The default implementation allows everything; it is the seam where a real moderator is plugged in (for example
/// Azure OpenAI content filters or an OpenAI moderation call) once a provider is chosen. Register a replacement with
/// the same interface to enable moderation without touching the chat pipeline.
/// </remarks>
public interface IContentSafety
{
    Task<SafetyVerdict> CheckAsync(string? text, CancellationToken cancellationToken = default);
}

/// <summary>The permissive default: no moderation. Replace it to enable content screening.</summary>
public sealed class AllowAllContentSafety : IContentSafety
{
    public Task<SafetyVerdict> CheckAsync(string? text, CancellationToken cancellationToken = default)
        => Task.FromResult(SafetyVerdict.Ok);
}
