using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Skycamp.ApiService.Data.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.ProjectManagement;

[Table("Todos", Schema = "projectmgmt")]
public class Todo
{
    [Key]
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    [MaxLength(500)]
    public string Text { get; set; } = null!;

    public DateOnly? DueDate { get; set; }

    // Undated todos sort last. Stored so that it can be indexed.
    public DateOnly DueDateSortKey { get; private set; }

    public string? PrimaryAssigneeId { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    public bool IsCompleted { get; set; }

    public DateTime? CompletedUtc { get; set; }

    public string? CreateUserId { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime LastUpdatedUtc { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;

    [ForeignKey(nameof(ProjectId))]
    public Project Project { get; set; } = null!;

    [ForeignKey(nameof(PrimaryAssigneeId))]
    public ApplicationUser PrimaryAssignee { get; set; } = null!;

    [ForeignKey(nameof(CreateUserId))]
    public ApplicationUser CreateUser { get; set; } = null!;
}

public class TodoConfiguration : IEntityTypeConfiguration<Todo>
{
    public void Configure(EntityTypeBuilder<Todo> builder)
    {
        builder.Property(m => m.Id)
           .HasValueGenerator<SequentialGuidValueGenerator>();

        builder.Property(m => m.DueDateSortKey)
            .HasComputedColumnSql("ISNULL([DueDate], DATEFROMPARTS(9999, 12, 31))", stored: true);

        // One per sort order of the listing. The clustered key on Id follows implicitly.
        builder.HasIndex(t => new { t.ProjectId, t.IsCompleted, t.Text });
        builder.HasIndex(t => new { t.ProjectId, t.Text });
        builder.HasIndex(t => new { t.ProjectId, t.DueDateSortKey });
        builder.HasIndex(t => new { t.ProjectId, t.CreatedUtc });

        builder.HasOne(t => t.Project)
            .WithMany()
            .HasForeignKey(t => t.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.PrimaryAssignee)
            .WithMany()
            .HasForeignKey(t => t.PrimaryAssigneeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.CreateUser)
            .WithMany()
            .HasForeignKey(t => t.CreateUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
