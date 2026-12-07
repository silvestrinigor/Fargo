using Fargo.Application.Inbox;
using Fargo.Core.Entities.Actors;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

/// <remarks>
/// Every write is a single statement that commits at once and bypasses the change tracker, so a failure while
/// applying a message cannot roll back the record of it. The statements repeat the table and column names of
/// <c>InboxMessageConfiguration</c>.
/// </remarks>
public sealed class InboxMessageRepository(FargoDbContext context) : IInboxMessageRepository
{
    public async Task<bool> TryReceiveAsync(
        Guid messageId,
        Guid actorGuid,
        string messageType,
        string? correlationId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var received = (int)InboxMessageStatus.Received;

        var inserted = await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO inbox_messages (message_id, actor_guid, message_type, status, correlation_id, received_at)
            VALUES ({messageId}, {actorGuid}, {messageType}, {received}, {correlationId}::text, {now})
            ON CONFLICT (message_id) DO NOTHING
            """,
            cancellationToken);

        return inserted > 0;
    }

    public async Task<InboxMessageStatus?> GetStatusAsync(Guid messageId, CancellationToken cancellationToken = default)
        => await context.InboxMessages
            .AsNoTracking()
            .Where(m => m.MessageId == messageId)
            .Select(m => (InboxMessageStatus?)m.Status)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<ActorType?> GetActorTypeAsync(Guid actorGuid, CancellationToken cancellationToken = default)
        => await context.Actors
            .AsNoTracking()
            .Where(a => a.Guid == actorGuid)
            .Select(a => (ActorType?)a.ActorType)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task MarkProcessedAsync(Guid messageId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var processed = (int)InboxMessageStatus.Processed;

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE inbox_messages SET status = {processed}, processed_at = {now}, error = NULL WHERE message_id = {messageId}",
            cancellationToken);
    }

    public async Task MarkFailedAsync(
        Guid messageId, string error, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var failed = (int)InboxMessageStatus.Failed;

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE inbox_messages SET status = {failed}, processed_at = {now}, error = {error} WHERE message_id = {messageId}",
            cancellationToken);
    }

    public Task<int> PurgeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
        => context.InboxMessages
            .Where(m => m.Status != InboxMessageStatus.Received && m.ReceivedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
}
