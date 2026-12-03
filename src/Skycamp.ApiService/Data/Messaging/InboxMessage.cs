using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.Messaging;

// Records that a consumer applied a message. Saved together with the consumer's own changes.
[Table("InboxMessages", Schema = "messaging")]
public class InboxMessage
{
    public Guid MessageId { get; set; }

    [MaxLength(100)]
    public string Consumer { get; set; } = null!;

    public DateTime ProcessedOnUtc { get; set; }
}

public class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.HasKey(m => new { m.MessageId, m.Consumer })
            .IsClustered(false);

        builder.HasIndex(m => m.ProcessedOnUtc)
            .IsClustered();
    }
}
