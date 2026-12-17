namespace Fargo.Web.Chat;

/// <summary>The message was rejected before reaching the model (for example it was too long).</summary>
public sealed class ChatInputException(string message) : Exception(message);

/// <summary>The user sent messages faster than the configured per-user limit allows.</summary>
public sealed class ChatRateLimitException() : Exception("Too many messages. Please wait a moment and try again.");

/// <summary>The content safety check blocked the message or the reply.</summary>
public sealed class ChatContentBlockedException() : Exception("The content was blocked by the safety check.");
