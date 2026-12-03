using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.TodoManagement.GetTodosByProject;

public sealed record GetTodosByProjectQuery : IQuery<GetTodosByProjectResult>, ICachedQuery<GetTodosByProjectResult>
{
    public required Guid ProjectId { get; set; }

    string ICachedQuery<GetTodosByProjectResult>.CacheKey => ProjectId.ToString("N");

    IReadOnlyList<string> ICachedQuery<GetTodosByProjectResult>.CacheTags => [CacheTags.ProjectTodos(ProjectId), CacheTags.UserProfiles];

    TimeSpan ICachedQuery<GetTodosByProjectResult>.CacheDuration => TimeSpan.FromMinutes(5);
}

public sealed class GetTodosByProjectQueryValidator : AbstractValidator<GetTodosByProjectQuery>
{
    public GetTodosByProjectQueryValidator()
    {
        RuleFor(x => x.ProjectId)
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
    public required byte[] RowVersion { get; init; }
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

public sealed class GetTodosByProjectQueryHandler(AccessGuard access, QueryCache cache) : IQueryHandler<GetTodosByProjectQuery, GetTodosByProjectResult>
{
    public async Task<GetTodosByProjectResult> ExecuteAsync(GetTodosByProjectQuery query, CancellationToken ct = default)
    {
        await access.RequireProjectAsync(query.ProjectId, Permission.ViewProject, ct);

        return await cache.GetAsync<GetTodosByProjectQuery, GetTodosByProjectResult>(query, ct);
    }
}

public sealed class GetTodosByProjectLoader(ApplicationDbContext dbContext) : ICachedQueryLoader<GetTodosByProjectQuery, GetTodosByProjectResult>
{
    public async Task<GetTodosByProjectResult> LoadAsync(GetTodosByProjectQuery query, CancellationToken ct)
    {
        var todos = await dbContext.Todos
            .Where(t => t.ProjectId == query.ProjectId)
            .OrderBy(t => t.IsCompleted)
            .ThenBy(t => t.Text)
            .Select(t => new GetTodosByProjectResultTodo
            {
                Id = t.Id,
                RowVersion = t.RowVersion,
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
