using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.GetTodosByProject;

public sealed class GetTodosByProjectEndpoint : MessageEndpoint<GetTodosByProjectRequest, GetTodosByProjectResponse, GetTodosByProjectQuery, GetTodosByProjectResult>
{
    public override void Configure()
    {
        Get("/todomanagement/projects/{ProjectId}/todos");
        Version(1);

        Description(b =>
        {
            b.WithName("GetTodosByProjectV1");
        });

        Summary(s =>
        {
            s.Summary = "Get todos by project";
            s.Description = "Retrieves the todos of a project one page at a time. Undated todos sort after dated ones.";
        });
    }

    public override GetTodosByProjectResponse MapFromResult(GetTodosByProjectResult e)
    {
        return new GetTodosByProjectResponse
        {
            NextCursor = e.NextCursor,
            Todos = e.Todos.Select(t => new GetTodosByProjectResponseTodo
            {
                Id = t.Id,
                Version = EntityVersion.Format(t.RowVersion),
                Text = t.Text,
                DueDate = t.DueDate,
                PrimaryAssigneeId = t.PrimaryAssigneeId,
                PrimaryAssigneeDisplayName = t.PrimaryAssigneeDisplayName,
                PrimaryAssigneeAvatarUrl = t.PrimaryAssigneeAvatarUrl,
                Notes = t.Notes,
                IsCompleted = t.IsCompleted,
                CompletedUtc = t.CompletedUtc,
                CreateUserId = t.CreateUserId,
                CreateUserDisplayName = t.CreateUserDisplayName,
                CreatedUtc = t.CreatedUtc,
                LastUpdatedUtc = t.LastUpdatedUtc
            }).ToList()
        };
    }

    public override GetTodosByProjectQuery MapToMessage(GetTodosByProjectRequest r)
    {
        return new GetTodosByProjectQuery
        {
            ProjectId = r.ProjectId,
            Status = r.Status ?? TodoStatus.All,
            AssigneeId = string.IsNullOrEmpty(r.AssigneeId) ? null : r.AssigneeId,
            Search = string.IsNullOrWhiteSpace(r.Search) ? null : r.Search.Trim(),
            DueFrom = r.DueFrom,
            DueTo = r.DueTo,
            Sort = r.Sort ?? TodoSort.Status,
            Order = r.Order ?? SortOrder.Asc,
            Limit = r.Limit ?? 50,
            Cursor = r.Cursor
        };
    }
}

public sealed record GetTodosByProjectRequest
{
    public Guid ProjectId { get; init; }
    public TodoStatus? Status { get; init; }
    public string? AssigneeId { get; init; }
    public string? Search { get; init; }
    public DateOnly? DueFrom { get; init; }
    public DateOnly? DueTo { get; init; }
    public TodoSort? Sort { get; init; }
    public SortOrder? Order { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetTodosByProjectResponse
{
    public List<GetTodosByProjectResponseTodo> Todos { get; set; } = [];
    public string? NextCursor { get; init; }
}

public sealed record GetTodosByProjectResponseTodo
{
    public required Guid Id { get; set; }
    public required string Version { get; init; }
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
