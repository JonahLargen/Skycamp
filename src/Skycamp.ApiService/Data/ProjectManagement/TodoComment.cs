using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Skycamp.ApiService.Data.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Skycamp.ApiService.Data.ProjectManagement;

[Table("TodoComments", Schema = "projectmgmt")]
public class TodoComment
{
    public const int MaxBodyLength = 4000;

    [Key]
    public Guid Id { get; set; }

    public Guid TodoId { get; set; }

    public string AuthorId { get; set; } = null!;

    // Plain text as entered, with mentions as CommentMarkup writes them. Empty once deleted.
    [MaxLength(MaxBodyLength)]
    public string Body { get; set; } = null!;

    public DateTime CreatedUtc { get; set; }

    public DateTime? EditedUtc { get; set; }

    public DateTime? DeletedUtc { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;

    [ForeignKey(nameof(TodoId))]
    public Todo Todo { get; set; } = null!;

    [ForeignKey(nameof(AuthorId))]
    public ApplicationUser Author { get; set; } = null!;

    public List<TodoCommentMention> Mentions { get; set; } = [];
}

[Table("TodoCommentMentions", Schema = "projectmgmt")]
public class TodoCommentMention
{
    public Guid CommentId { get; set; }

    public string UserId { get; set; } = null!;

    [ForeignKey(nameof(CommentId))]
    public TodoComment Comment { get; set; } = null!;

    [ForeignKey(nameof(UserId))]
    public ApplicationUser User { get; set; } = null!;
}

public class TodoCommentConfiguration : IEntityTypeConfiguration<TodoComment>
{
    public void Configure(EntityTypeBuilder<TodoComment> builder)
    {
        builder.Property(c => c.Id)
            .HasValueGenerator<SequentialGuidValueGenerator>();

        // The clustered key on Id follows implicitly.
        builder.HasIndex(c => new { c.TodoId, c.CreatedUtc });

        builder.HasOne(c => c.Todo)
            .WithMany()
            .HasForeignKey(c => c.TodoId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Author)
            .WithMany()
            .HasForeignKey(c => c.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class TodoCommentMentionConfiguration : IEntityTypeConfiguration<TodoCommentMention>
{
    public void Configure(EntityTypeBuilder<TodoCommentMention> builder)
    {
        builder.HasKey(m => new { m.CommentId, m.UserId });

        builder.HasOne(m => m.Comment)
            .WithMany(c => c.Mentions)
            .HasForeignKey(m => m.CommentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
