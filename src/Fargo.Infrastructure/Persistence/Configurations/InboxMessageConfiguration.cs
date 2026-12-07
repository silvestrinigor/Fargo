using Fargo.Application.Inbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fargo.Infrastructure.Persistence.Configurations;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    /// <summary>
    /// <c>InboxMessageRepository</c> repeats the table name in its raw statements, so keep the two in sync.
    /// </summary>
    public const string TableName = "inbox_messages";

    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable(TableName);

        // The producer's message id: the primary key is what makes a redelivery a conflict instead of a second row.
        builder.HasKey(m => m.MessageId);

        builder.Property(m => m.MessageId).ValueGeneratedNever();

        // Not a foreign key: a message from an unknown or deleted actor is still recorded.
        builder.HasIndex(m => m.ActorGuid);

        builder.Property(m => m.MessageType).HasMaxLength(InboxMessage.MessageTypeMaxLength);

        builder.Property(m => m.CorrelationId).HasMaxLength(InboxMessage.CorrelationIdMaxLength);

        builder.Property(m => m.Error).HasMaxLength(InboxMessage.ErrorMaxLength);

        // Retention purge of finished rows.
        builder.HasIndex(m => m.ReceivedAt);
    }
}
