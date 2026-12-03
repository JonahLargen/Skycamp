using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;
using System.Text.Json;

namespace Skycamp.ApiService.Features.TodoManagement.GetMyTodos;

public enum MyTodosStatus
{
    All,
    Open,
    Completed
}

public sealed record GetMyTodosQuery : IQuery<GetMyTodosResult>
{
    public required Guid WorkspaceId { get; init; }
    public MyTodosStatus Status { get; init; }
    public DateOnly? DueFrom { get; init; }
    public DateOnly? DueTo { get; init; }
    public int Limit { get; init; } = 50;
    public string? Cursor { get; init; }

    public string Scope(string userId) => $"my-todos:{userId}:{JsonSerializer.Serialize(this with { Cursor = null, Limit = 0 })}";
}

public sealed class GetMyTodosQueryValidator : AbstractValidator<GetMyTodosQuery>
{
    public GetMyTodosQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.Status)
            .IsInEnum();

        RuleFor(x => x.DueTo)
            .GreaterThanOrEqualTo(x => x.DueFrom)
            .When(x => x.DueFrom is not null && x.DueTo is not null);

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetMyTodosResult(List<GetMyTodosResultTodo> Todos, string? NextCursor);

public sealed record GetMyTodosResultTodo
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required Guid ProjectId { get; init; }
    public required string ProjectName { get; init; }
    public required Role ProjectRoleName { get; init; }
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Notes { get; init; }
    public required bool IsCompleted { get; init; }
    public DateTime? CompletedUtc { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
}

public sealed record GetMyTodosPosition(DateOnly DueDateSortKey, Guid Id);

public sealed class GetMyTodosQueryHandler(ApplicationDbContext dbContext, AccessGuard access, CursorProtector cursors)
    : IQueryHandler<GetMyTodosQuery, GetMyTodosResult>
{
    public async Task<GetMyTodosResult> ExecuteAsync(GetMyTodosQuery query, CancellationToken ct = default)
    {
        var (workspace, _, user) = await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);
        var scope = query.Scope(user.Id);
        var position = cursors.Unprotect<GetMyTodosPosition>(scope, query.Cursor);

        // Archived projects take no changes, so their todos are nothing to work on.
        var todos = dbContext.Todos.Where(t => t.PrimaryAssigneeId == user.Id
            && t.Project.WorkspaceId == workspace.Id
            && t.Project.ArchivedUtc == null
            && t.Project.Users.Any(u => u.UserId == user.Id));

        var items = await new Keyset<Todo>()
            .By(t => t.DueDateSortKey, position?.DueDateSortKey ?? default)
            .By(t => t.Id, position?.Id ?? default)
            .Apply(Filter(todos, query), isDescending: false, isFirstPage: position is null)
            .Take(query.Limit + 1)
            .Select(t => new GetMyTodosResultTodo
            {
                Id = t.Id,
                RowVersion = t.RowVersion,
                ProjectId = t.ProjectId,
                ProjectName = t.Project.Name,
                ProjectRoleName = t.Project.Users.Where(u => u.UserId == user.Id).Select(u => u.RoleName).First(),
                Text = t.Text,
                DueDate = t.DueDate,
                Notes = t.Notes,
                IsCompleted = t.IsCompleted,
                CompletedUtc = t.CompletedUtc,
                CreatedUtc = t.CreatedUtc,
                LastUpdatedUtc = t.LastUpdatedUtc
            })
            .ToListAsync(ct);

        var page = items.Take(query.Limit).ToList();

        return new GetMyTodosResult(
            page,
            items.Count > page.Count ? cursors.Protect(scope, new GetMyTodosPosition(page[^1].DueDate ?? DateOnly.MaxValue, page[^1].Id)) : null);
    }

    // The sort key is what the index holds. Undated todos match no range.
    private static IQueryable<Todo> Filter(IQueryable<Todo> todos, GetMyTodosQuery query)
    {
        if (query.Status != MyTodosStatus.All)
        {
            var isCompleted = query.Status == MyTodosStatus.Completed;
            todos = todos.Where(t => t.IsCompleted == isCompleted);
        }

        if (query.DueFrom is { } dueFrom)
        {
            todos = todos.Where(t => t.DueDateSortKey >= dueFrom && t.DueDate != null);
        }

        if (query.DueTo is { } dueTo)
        {
            todos = todos.Where(t => t.DueDateSortKey <= dueTo && t.DueDate != null);
        }

        return todos;
    }
}
