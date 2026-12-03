using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Common.Comments;

public sealed class CommentOptions
{
    public const string SectionName = "Comments";

    [Range(typeof(TimeSpan), "00:00:00", "30.00:00:00")]
    public TimeSpan EditWindow { get; set; } = TimeSpan.FromMinutes(15);
}
