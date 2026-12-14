using Fargo.Core.Common;

namespace Fargo.Application.Common.Exceptions;

/// <summary>
/// The idempotency key was already used for a different operation, so replaying its stored result would answer
/// the wrong question: either for another command, or for the same command with a different request body.
/// </summary>
public sealed class IdempotencyKeyReusedFargoApplicationException : FargoApplicationException
{
    public IdempotencyKeyReusedFargoApplicationException(Guid key, string commandName)
        : base(
            $"The idempotency key '{key}' was already used for a different operation ({commandName}). Use a new key for a new request.",
            FargoErrorType.InvalidOperation)
        => Key = key;

    private IdempotencyKeyReusedFargoApplicationException(Guid key, string message, bool _)
        : base(message, FargoErrorType.InvalidOperation)
        => Key = key;

    public Guid Key { get; }

    public static IdempotencyKeyReusedFargoApplicationException ForDifferentRequest(Guid key)
        => new(
            key,
            $"The idempotency key '{key}' was already used with a different request. Reuse a key only to retry the same request, and use a new key for a new one.",
            true);
}
