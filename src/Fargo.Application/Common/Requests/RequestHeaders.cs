namespace Fargo.Application.Common.Requests;

/// <summary>
/// Request headers the server reads that are not part of authentication.
/// </summary>
public static class RequestHeaders
{
    /// <summary>
    /// Names the kind of client that sent the request. The value <see cref="LlmClientKind"/> says an LLM agent
    /// made it.
    /// </summary>
    public const string ClientKind = "X-Fargo-Client-Kind";

    public const string LlmClientKind = "llm";
}
