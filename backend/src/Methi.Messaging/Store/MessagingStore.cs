using System.Diagnostics;
using System.Text.Json;
using Methi.Messaging.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Methi.Messaging.Store;

/// <summary>Adds the outbox and inbox tables to a service's database.</summary>
public static class MessagingStore
{
    public static void AddOutbox(this ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OutboxMessage>(builder =>
        {
            builder.ToTable("OutboxMessages");
            builder.HasKey(message => message.Sequence);
            builder.Property(message => message.Type).HasMaxLength(100);
            builder.Property(message => message.Exchange).HasMaxLength(100);
            builder.Property(message => message.RoutingKey).HasMaxLength(100);
            builder.Property(message => message.TraceParent).HasMaxLength(100);
            builder.Property(message => message.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
            builder.HasIndex(message => message.Sequence, "IX_OutboxMessages_Unsent").HasFilter("[SentAt] IS NULL");
        });

    public static void AddInbox(this ModelBuilder modelBuilder) =>
        modelBuilder.Entity<InboxMessage>(builder =>
        {
            builder.ToTable("InboxMessages");
            builder.HasKey(message => message.MessageId);
            builder.Property(message => message.MessageId).ValueGeneratedNever();
        });

    /// <summary>
    /// Queues a message. It is sent only if the next <c>SaveChanges</c> succeeds, and it is saved in
    /// the same transaction as every other change.
    /// </summary>
    public static void AddToOutbox<TMessage>(this DbContext database, TMessage message)
        where TMessage : IMessage =>
        database.Set<OutboxMessage>().Add(new OutboxMessage
        {
            MessageId = Guid.CreateVersion7(),
            Type = typeof(TMessage).Name,
            Exchange = TMessage.Route.Exchange,
            RoutingKey = TMessage.Route.RoutingKey,
            Payload = JsonSerializer.Serialize(message, MessageJson.Options),
            IsSensitive = message is ISensitiveMessage,
            // The receiver continues the trace of whatever caused this message.
            TraceParent = Activity.Current?.Id,
        });
}
