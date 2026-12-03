using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Common.Comments;

public static class MentionRules
{
    private const int MaxMentions = 20;

    public static IRuleBuilderOptions<T, string> IsCommentBody<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .MaximumLength(TodoComment.MaxBodyLength)
        .Must(body => body is null || !CommentMarkup.HasControlCharacters(body))
        .WithMessage("Body must not contain control characters")
        .Must(body => body is null || CommentMarkup.FindMentions(body).Count <= MaxMentions)
        .WithMessage($"Body can mention at most {MaxMentions} people");

    public static async Task RequireMembersAsync(this ApplicationDbContext dbContext, Guid projectId, IReadOnlyCollection<string> userIds, CancellationToken ct)
    {
        if (userIds.Count > 0 && await dbContext.ProjectUsers.CountAsync(pu => pu.ProjectId == projectId && userIds.Contains(pu.UserId), ct) < userIds.Count)
        {
            throw new DomainException(CommentErrors.MentionNotMember);
        }
    }
}
