using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.TodoManagement.GetTodosByProject;

public sealed record GetTodosByProjectQuery : IQuery<GetTodosByProjectResult>
{
    public required Guid ProjectId { get; set; }
    public required string UserName { get; set; }
}

public sealed class GetTodosByProjectQueryValidator : AbstractValidator<GetTodosByProjectQuery>
{
    public GetTodosByProjectQueryValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.UserName)
            .NotEmpty();
    }
}

public sealed record GetTodosByProjectResult
{
    public List<GetTodosByProjectResultTodo> Todos { get; set; } = [];
}

public sealed record GetTodosByProjectResultTodo
{
    public required Guid Id { get; set; }
    public required string Text { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? PrimaryAssigneeDisplayName { get; set; }
    public string? PrimaryAssigneeAvatarUrl { get; set; }
    public string? Notes { get; set; }
    public required bool IsCompleted { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public string? CreateUserId { get; set; }
    public string? CreateUserDisplayName { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime LastUpdatedUtc { get; set; }
}

public sealed class GetTodosByProjectQueryHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetTodosByProjectQuery, GetTodosByProjectResult>, IQueryHandler<GetTodosByProjectQuery, GetTodosByProjectResult>
{
    public override async Task<GetTodosByProjectResult> ExecuteAsync(GetTodosByProjectQuery query, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(query.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var project = await dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == query.ProjectId, ct);

        if (project == null)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == user.Id, ct);

        if (projectUser == null)
        {
            ThrowError("You do not have access to this project", statusCode: 403);
        }

        var todos = await dbContext.Todos
            .Include(t => t.PrimaryAssignee)
            .Include(t => t.CreateUser)
            .Where(t => t.ProjectId == query.ProjectId)
            .OrderBy(t => t.IsCompleted)
            .ThenBy(t => t.Text)
            .Select(t => new GetTodosByProjectResultTodo
            {
                Id = t.Id,
                Text = t.Text,
                DueDate = t.DueDate,
                PrimaryAssigneeId = t.PrimaryAssigneeId,
                PrimaryAssigneeDisplayName = t.PrimaryAssignee.DisplayName,
                PrimaryAssigneeAvatarUrl = t.PrimaryAssignee.AvatarUrl,
                Notes = t.Notes,
                IsCompleted = t.IsCompleted,
                CompletedUtc = t.CompletedUtc,
                CreateUserId = t.CreateUserId,
                CreateUserDisplayName = t.CreateUser.DisplayName,
                CreatedUtc = t.CreatedUtc,
                LastUpdatedUtc = t.LastUpdatedUtc
            })
            .ToListAsync(ct);

        return new GetTodosByProjectResult
        {
            Todos = todos
        };
    }
}
