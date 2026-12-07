using Fargo.Application.Abstractions;

namespace Fargo.Application.Inbox;

/// <summary>
/// Deletes inbox messages that are finished (processed or failed) and were received before <paramref name="Cutoff"/>.
/// </summary>
public sealed record PurgeProcessedInboxCommand(DateTimeOffset Cutoff) : ICommand<int>, INonAuditedCommand;

public sealed class PurgeProcessedInboxCommandHandler(IInboxMessageRepository repository)
    : ICommandHandler<PurgeProcessedInboxCommand, int>
{
    public Task<int> HandleAsync(PurgeProcessedInboxCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return repository.PurgeAsync(command.Cutoff, cancellationToken);
    }
}
