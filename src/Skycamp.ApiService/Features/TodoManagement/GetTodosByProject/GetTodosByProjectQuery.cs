using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;
using System.Text.Json;

namespace Skycamp.ApiService.Features.TodoManagement.GetTodosByProject;

public enum TodoStatus
{
    All,
    Open,
    Completed
}

public enum TodoSort
{
    Status,
    Text,
    DueDate,
    Created
}

public enum SortOrder
{
    Asc,
    Desc
}

public sealed record GetTodosByProjectQuery : IQuery<GetTodosByProjectResult>, ICachedQuery<GetTodosByProjectPage>
{
    public required Guid ProjectId { get; set; }
    public TodoStatus Status { get; init; }
    public string? AssigneeId { get; init; }
    public string? Search { get; init; }
    public DateOnly? DueFrom { get; init; }
    public DateOnly? DueTo { get; init; }
    public TodoSort Sort { get; init; }
    public SortOrder Order { get; init; }
    public int Limit { get; init; } = 50;
    public string? Cursor { get; init; }

    // Filtered and later pages are too varied to be worth keeping.
    public bool IsCacheable() => Cursor is null && AssigneeId is null && Search is null && DueFrom is null && DueTo is null;

    public string Scope() => JsonSerializer.Serialize(this with { Cursor = null, Limit = 0 });

    string ICachedQuery<GetTodosByProjectPage>.CacheKey => $"{ProjectId:N}:{Status}:{Sort}:{Order}:{Limit}";

    IReadOnlyList<string> ICachedQuery<GetTodosByProjectPage>.CacheTags => [CacheTags.ProjectTodos(ProjectId), CacheTags.UserProfiles];

    TimeSpan ICachedQuery<GetTodosByProjectPage>.CacheDuration => TimeSpan.FromMinutes(5);
}

public sealed class GetTodosByProjectQueryValidator : AbstractValidator<GetTodosByProjectQuery>
{
    public GetTodosByProjectQueryValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.Status)
            .IsInEnum();

        RuleFor(x => x.Sort)
            .IsInEnum();

        RuleFor(x => x.Order)
            .IsInEnum();

        RuleFor(x => x.Search)
            .MaximumLength(100);

        RuleFor(x => x.AssigneeId)
            .MaximumLength(450);

        RuleFor(x => x.DueTo)
            .GreaterThanOrEqualTo(x => x.DueFrom)
            .When(x => x.DueFrom is not null && x.DueTo is not null);

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetTodosByProjectResult
{
    public List<GetTodosByProjectResultTodo> Todos { get; set; } = [];
    public string? NextCursor { get; init; }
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

public sealed record GetTodosByProjectPage(List<GetTodosByProjectResultTodo> Todos, bool HasMore);

public sealed record GetTodosByProjectPosition(bool IsCompleted, string Text, DateOnly DueDateSortKey, DateTime CreatedUtc, Guid Id);

public sealed class GetTodosByProjectQueryHandler(
    AccessGuard access,
    QueryCache cache,
    CursorProtector cursors,
    ICachedQueryLoader<GetTodosByProjectQuery, GetTodosByProjectPage> loader) : IQueryHandler<GetTodosByProjectQuery, GetTodosByProjectResult>
{
    public async Task<GetTodosByProjectResult> ExecuteAsync(GetTodosByProjectQuery query, CancellationToken ct = default)
    {
        await access.RequireProjectAsync(query.ProjectId, Permission.ViewProject, ct);

        var page = query.IsCacheable()
            ? await cache.GetAsync<GetTodosByProjectQuery, GetTodosByProjectPage>(query, ct)
            : await loader.LoadAsync(query, ct);

        return new GetTodosByProjectResult
        {
            Todos = page.Todos,
            NextCursor = page.HasMore ? cursors.Protect(query.Scope(), PositionOf(page.Todos[^1])) : null
        };
    }

    private static GetTodosByProjectPosition PositionOf(GetTodosByProjectResultTodo todo) =>
        new(todo.IsCompleted, todo.Text, todo.DueDate ?? DateOnly.MaxValue, todo.CreatedUtc, todo.Id);
}

public sealed class GetTodosByProjectLoader(ApplicationDbContext dbContext, CursorProtector cursors)
    : ICachedQueryLoader<GetTodosByProjectQuery, GetTodosByProjectPage>
{
    public async Task<GetTodosByProjectPage> LoadAsync(GetTodosByProjectQuery query, CancellationToken ct)
    {
        var position = cursors.Unprotect<GetTodosByProjectPosition>(query.Scope(), query.Cursor);

        var todos = await KeysetFor(query.Sort, position)
            .Apply(Filter(query), query.Order == SortOrder.Desc, isFirstPage: position is null)
            .Take(query.Limit + 1)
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

        return new GetTodosByProjectPage(todos.Take(query.Limit).ToList(), todos.Count > query.Limit);
    }

    private IQueryable<Todo> Filter(GetTodosByProjectQuery query)
    {
        var todos = dbContext.Todos.Where(t => t.ProjectId == query.ProjectId);

        if (query.Status != TodoStatus.All)
        {
            var isCompleted = query.Status == TodoStatus.Completed;
            todos = todos.Where(t => t.IsCompleted == isCompleted);
        }

        if (query.AssigneeId is not null)
        {
            todos = todos.Where(t => t.PrimaryAssigneeId == query.AssigneeId);
        }

        if (query.Search is not null)
        {
            todos = todos.Where(t => t.Text.Contains(query.Search) || t.Notes!.Contains(query.Search));
        }

        if (query.DueFrom is not null)
        {
            todos = todos.Where(t => t.DueDate >= query.DueFrom);
        }

        if (query.DueTo is not null)
        {
            todos = todos.Where(t => t.DueDate <= query.DueTo);
        }

        return todos;
    }

    private static Keyset<Todo> KeysetFor(TodoSort sort, GetTodosByProjectPosition? position)
    {
        var keyset = new Keyset<Todo>();

        keyset = sort switch
        {
            TodoSort.Text => keyset.By(t => t.Text, position?.Text ?? ""),
            TodoSort.DueDate => keyset.By(t => t.DueDateSortKey, position?.DueDateSortKey ?? default),
            TodoSort.Created => keyset.By(t => t.CreatedUtc, position?.CreatedUtc ?? default),
            _ => keyset.By(t => t.IsCompleted, position?.IsCompleted ?? false).By(t => t.Text, position?.Text ?? "")
        };

        return keyset.By(t => t.Id, position?.Id ?? default);
    }
}
