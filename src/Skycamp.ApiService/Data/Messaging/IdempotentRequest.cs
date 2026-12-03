using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.Messaging;

// Keys belong to the user who sent them. Nobody else can look up or occupy them.
[Table("IdempotentRequests", Schema = "messaging")]
public class IdempotentRequest
{
    public const int MaxKeyLength = 128;

    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    [MaxLength(450)]
    public string UserId { get; set; } = null!;

    [MaxLength(MaxKeyLength)]
    public string Key { get; set; } = null!;

    [MaxLength(32)]
    public byte[] RequestHash { get; set; } = null!;

    public string Response { get; set; } = null!;

    public DateTime ExpiresUtc { get; set; }
}

public class IdempotentRequestConfiguration : IEntityTypeConfiguration<IdempotentRequest>
{
    public void Configure(EntityTypeBuilder<IdempotentRequest> builder)
    {
        builder.HasKey(r => new { r.UserId, r.Key })
            .IsClustered(false);

        builder.HasIndex(r => r.ExpiresUtc)
            .IsClustered();

        // The default collation would treat keys that differ in case as one.
        builder.Property(r => r.Key)
            .IsUnicode(false)
            .UseCollation("Latin1_General_100_BIN2");
    }
}
