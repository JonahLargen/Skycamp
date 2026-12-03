using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.ProjectManagement;

// Every project has exactly one done column, which holds its completed todos, and at least one other.
[Table("BoardColumns", Schema = "projectmgmt")]
public class BoardColumn
{
    public const int MaxPerProject = 20;

    [Key]
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    [MaxLength(50)]
    public string Name { get; set; } = null!;

    public int Position { get; set; }

    public bool IsDone { get; set; }

    public int? WipLimit { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;

    [ForeignKey(nameof(ProjectId))]
    public Project Project { get; set; } = null!;

    // The AddBoards migration creates the same set for projects that are older than boards.
    public static IReadOnlyList<BoardColumn> CreateDefaults(Project project) =>
    [
        new() { Project = project, Name = "To do", Position = 0 },
        new() { Project = project, Name = "In progress", Position = 1 },
        new() { Project = project, Name = "Done", Position = 2, IsDone = true }
    ];
}

public class BoardColumnConfiguration : IEntityTypeConfiguration<BoardColumn>
{
    public void Configure(EntityTypeBuilder<BoardColumn> builder)
    {
        builder.Property(c => c.Id)
            .HasValueGenerator<SequentialGuidValueGenerator>();

        builder.HasIndex(c => new { c.ProjectId, c.Position });

        builder.HasIndex(c => c.ProjectId, "IX_BoardColumns_Done")
            .IsUnique()
            .HasFilter("[IsDone] = 1");

        builder.HasOne(c => c.Project)
            .WithMany()
            .HasForeignKey(c => c.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
