using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Skycamp.ApiService.Data.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Skycamp.ApiService.Data.Notifications;

// Stored and transferred by name.
[JsonConverter(typeof(JsonStringEnumConverter<NotificationType>))]
public enum NotificationType
{
    TodoAssigned,
    TodoDueSoon,
    ProjectArchived,
    RoleChanged,
    Mentioned
}

// Keeps the names it was created with and refers to projects and todos that may be gone by now.
[Table("Notifications", Schema = "notifications")]
public class Notification
{
    public const int MaxSubjectLength = 500;

    [Key]
    public Guid Id { get; set; }

    public string UserId { get; set; } = null!;

    [MaxLength(50)]
    public NotificationType Type { get; set; }

    // Identifies the occasion. A user is notified of it once, however often it is processed.
    [MaxLength(100)]
    public string Source { get; set; } = null!;

    public Guid? WorkspaceId { get; set; }

    public Guid? ProjectId { get; set; }

    public Guid? TodoId { get; set; }

    [MaxLength(100)]
    public string? ActorDisplayName { get; set; }

    [MaxLength(MaxSubjectLength)]
    public string Subject { get; set; } = null!;

    // The project, due date or role, depending on the type.
    [MaxLength(200)]
    public string? Detail { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? ReadUtc { get; set; }

    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.Property(n => n.Id)
            .HasValueGenerator<SequentialGuidValueGenerator>();

        builder.Property(n => n.Type)
            .HasConversion<string>();

        builder.Property(n => n.Source)
            .IsUnicode(false);

        builder.HasIndex(n => new { n.UserId, n.Source })
            .IsUnique();

        // The clustered key on Id follows implicitly.
        builder.HasIndex(n => new { n.UserId, n.CreatedUtc });

        builder.HasIndex(n => new { n.UserId, n.CreatedUtc }, "IX_Notifications_Unread")
            .HasFilter("[ReadUtc] IS NULL");

        builder.HasIndex(n => n.CreatedUtc);

        builder.HasOne(n => n.User)
            .WithMany()
            .HasForeignKey(n => n.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
