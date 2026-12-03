using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics;

namespace Skycamp.ApiService.Data.Messaging;

[Table("OutboxMessages", Schema = "messaging")]
public class OutboxMessage
{
    public const int MaxErrorLength = 2000;

    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public Guid Id { get; set; }

    // Insert order. Timestamps can tie or run backwards between instances.
    public long Sequence { get; private set; }

    [MaxLength(200)]
    public string Type { get; set; } = null!;

    [MaxLength(128)]
    public string PartitionKey { get; set; } = null!;

    public string Payload { get; set; } = null!;

    public DateTime OccurredOnUtc { get; set; }

    [MaxLength(128)]
    public string? TraceParent { get; set; }

    [MaxLength(512)]
    public string? TraceState { get; set; }

    // Every send, failed or not. Sets the delay before the next one.
    public int Attempts { get; set; }

    // The sends that failed because of the message itself. Too many dead letter it.
    public int Rejections { get; set; }

    public DateTime? NextAttemptOnUtc { get; set; }

    public Guid? LockId { get; set; }

    public DateTime? LockedUntilUtc { get; set; }

    [MaxLength(MaxErrorLength)]
    public string? LastError { get; set; }

    public DateTime? ProcessedOnUtc { get; set; }

    public DateTime? DeadLetteredOnUtc { get; set; }

    public static OutboxMessage Create(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        var traceState = Activity.Current?.TraceStateString;

        return new OutboxMessage
        {
            Id = integrationEvent.EventId,
            Type = IntegrationEventSerializer.GetTypeName(integrationEvent.GetType()),
            PartitionKey = integrationEvent.PartitionKey,
            Payload = IntegrationEventSerializer.Serialize(integrationEvent),
            OccurredOnUtc = integrationEvent.OccurredUtc,
            TraceParent = Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity ? activity.Id : null,
            // A truncated tracestate is invalid, and losing it only loses vendor data.
            TraceState = traceState is { Length: <= 512 } ? traceState : null
        };
    }
}

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    private const string PendingFilter = "[ProcessedOnUtc] IS NULL AND [DeadLetteredOnUtc] IS NULL";

    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.HasKey(m => m.Id)
            .IsClustered(false);

        builder.Property(m => m.Sequence)
            .UseIdentityColumn();

        builder.HasIndex(m => m.Sequence)
            .IsUnique()
            .IsClustered();

        builder.HasIndex(m => m.Sequence, "IX_Outbox_Pending")
            .HasFilter(PendingFilter)
            .IncludeProperties(m => new { m.PartitionKey, m.OccurredOnUtc, m.LockId });

        builder.HasIndex(m => new { m.PartitionKey, m.Sequence }, "IX_Outbox_PendingByPartition")
            .HasFilter(PendingFilter)
            .IncludeProperties(m => new { m.NextAttemptOnUtc, m.LockedUntilUtc });

        builder.HasIndex(m => m.ProcessedOnUtc, "IX_Outbox_Processed")
            .HasFilter("[ProcessedOnUtc] IS NOT NULL");

        builder.HasIndex(m => m.DeadLetteredOnUtc, "IX_Outbox_DeadLettered")
            .HasFilter("[DeadLetteredOnUtc] IS NOT NULL");
    }
}
