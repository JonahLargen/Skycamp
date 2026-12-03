using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.GetMyTodos;

public sealed class GetMyTodosEndpoint : MessageEndpoint<GetMyTodosRequest, GetMyTodosResponse, GetMyTodosQuery, GetMyTodosResult>
{
    public override void Configure()
    {
        Get("/todomanagement/workspaces/{WorkspaceId}/my-todos");
        Version(1);

        Description(b =>
        {
            b.WithName("GetMyTodosV1");
        });

        Summary(s =>
        {
            s.Summary = "Get the caller's todos in a workspace";
            s.Description = "Retrieves the todos assigned to the caller in the active projects they belong to, one page at a time and by due date. Undated todos sort last and match no due date range.";
        });
    }

    public override GetMyTodosQuery MapToMessage(GetMyTodosRequest r)
    {
        return new GetMyTodosQuery
        {
            WorkspaceId = r.WorkspaceId,
            Status = r.Status ?? MyTodosStatus.All,
            DueFrom = r.DueFrom,
            DueTo = r.DueTo,
            Limit = r.Limit ?? 50,
            Cursor = r.Cursor
        };
    }

    public override GetMyTodosResponse MapFromResult(GetMyTodosResult e)
    {
        return new GetMyTodosResponse
        {
            NextCursor = e.NextCursor,
            Todos = e.Todos.Select(t => new GetMyTodosResponseTodo
            {
                Id = t.Id,
                Version = EntityVersion.Format(t.RowVersion),
                ProjectId = t.ProjectId,
                ProjectName = t.ProjectName,
                ProjectRoleName = t.ProjectRoleName.ToString(),
                Text = t.Text,
                DueDate = t.DueDate,
                Notes = t.Notes,
                IsCompleted = t.IsCompleted,
                CompletedUtc = t.CompletedUtc,
                CreatedUtc = t.CreatedUtc,
                LastUpdatedUtc = t.LastUpdatedUtc
            }).ToList()
        };
    }
}

public sealed record GetMyTodosRequest
{
    public Guid WorkspaceId { get; init; }
    public MyTodosStatus? Status { get; init; }
    public DateOnly? DueFrom { get; init; }
    public DateOnly? DueTo { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetMyTodosResponse
{
    public required List<GetMyTodosResponseTodo> Todos { get; init; }
    public string? NextCursor { get; init; }
}

public sealed record GetMyTodosResponseTodo
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required Guid ProjectId { get; init; }
    public required string ProjectName { get; init; }
    public required string ProjectRoleName { get; init; }
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Notes { get; init; }
    public required bool IsCompleted { get; init; }
    public DateTime? CompletedUtc { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
}
