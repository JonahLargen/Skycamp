using System.Net;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

// One valid request per endpoint together with who may send it.
public static class EndpointCatalog
{
    private static readonly Actor[] _everyone =
        [Actor.Owner, Actor.Admin, Actor.Member, Actor.Viewer, Actor.Colleague, Actor.Outsider, Actor.Operator];

    private static readonly Actor[] _workspaceMembers = [Actor.Owner, Actor.Admin, Actor.Member, Actor.Viewer, Actor.Colleague];
    private static readonly Actor[] _workspaceContributors = [Actor.Owner, Actor.Admin, Actor.Member, Actor.Colleague];
    private static readonly Actor[] _workspaceManagers = [Actor.Owner, Actor.Admin, Actor.Colleague];
    private static readonly Actor[] _projectMembers = [Actor.Owner, Actor.Admin, Actor.Member, Actor.Viewer];
    private static readonly Actor[] _projectContributors = [Actor.Owner, Actor.Admin, Actor.Member];
    private static readonly Actor[] _projectManagers = [Actor.Owner, Actor.Admin];

    public static IReadOnlyDictionary<string, EndpointCase> All { get; } = new EndpointCase[]
    {
        // Users
        new("SyncUserV1", HttpMethod.Post, _ => "/users/sync", [Actor.Operator],
            _ => new { loginProvider = "Auth0", providerKey = "auth0|newcomer", email = "newcomer@example.test" }),
        new("GetUserByIdV1", HttpMethod.Get, _ => $"/users/{World.UserId(Actor.Owner)}", [Actor.Operator]),

        // Workspaces
        new("CreateWorkspaceV1", HttpMethod.Post, _ => "/projectmanagement/workspaces", _everyone,
            _ => new { name = "New workspace" }),
        new("GetWorkspacesV1", HttpMethod.Get, _ => "/projectmanagement/workspaces", _everyone),
        new("UpdateWorkspaceV1", HttpMethod.Put, Workspace, _workspaceManagers, _ => new { name = "Renamed" })
        {
            HasWorkspace = true
        },
        new("DeleteWorkspaceV1", HttpMethod.Delete, Workspace, _workspaceManagers)
        {
            HasWorkspace = true
        },
        new("GetWorkspaceUsersV1", HttpMethod.Get, w => $"{Workspace(w)}/users", _workspaceMembers)
        {
            HasWorkspace = true
        },
        new("AddWorkspaceUserV1", HttpMethod.Post, w => $"{Workspace(w)}/users", _workspaceManagers,
            _ => new { userId = World.UserId(Actor.Outsider), roleName = "Member" })
        {
            HasWorkspace = true
        },
        new("UpdateWorkspaceUserV1", HttpMethod.Put, w => $"{Workspace(w)}/users/{World.UserId(Actor.Viewer)}", _workspaceManagers,
            _ => new { roleName = "Member" })
        {
            HasWorkspace = true
        },
        new("RemoveWorkspaceUserV1", HttpMethod.Delete, w => $"{Workspace(w)}/users/{World.UserId(Actor.Viewer)}", _workspaceManagers)
        {
            HasWorkspace = true
        },
        new("GetAllAccessProjectsV1", HttpMethod.Get, w => $"{Workspace(w)}/all-access-projects", _workspaceMembers)
        {
            HasWorkspace = true
        },

        // Projects
        new("CreateProjectV1", HttpMethod.Post, w => $"{Workspace(w)}/projects", _workspaceContributors,
            _ => new { name = "New project" })
        {
            HasWorkspace = true
        },

        new("GetProjectsByWorkspaceIdV1", HttpMethod.Get, w => $"{Workspace(w)}/projects", _workspaceMembers)
        {
            HasWorkspace = true
        },
        new("GetProjectByIdV1", HttpMethod.Get, Project, _projectMembers) { HasProject = true },
        new("UpdateProjectV1", HttpMethod.Put, Project, _projectManagers, _ => new { name = "Renamed", isAllAccess = false })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("DeleteProjectV1", HttpMethod.Delete, Project, _projectManagers) { HasProject = true },
        new("UpdateProjectDatesV1", HttpMethod.Post, w => $"{Project(w)}/updatedates", _projectManagers,
            _ => new { startDate = "2030-01-01", endDate = "2030-02-01" })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("DeleteProjectDatesV1", HttpMethod.Post, w => $"{Project(w)}/deletedates", _projectManagers, _ => new { })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("UpdateProjectProgressV1", HttpMethod.Post, w => $"{Project(w)}/updateprogress", _projectManagers,
            _ => new { progress = 0.5m })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("ArchiveProjectV1", HttpMethod.Post, w => $"{Project(w)}/archive", _projectManagers)
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("UnarchiveProjectV1", HttpMethod.Post, w => $"{Project(w with { ProjectId = w.ArchivedProjectId })}/unarchive", _projectManagers)
        {
            HasProject = true
        },
        new("ToggleProjectFavoriteV1", HttpMethod.Post, w => $"{Project(w)}/toggle-favorite", _projectMembers) { HasProject = true },
        new("AddProjectUserV1", HttpMethod.Post, w => $"{Project(w)}/users", _projectManagers,
            _ => new { userId = World.UserId(Actor.Colleague), roleName = "Member" })
        {
            HasProject = true
        },
        new("UpdateProjectUserV1", HttpMethod.Put, w => $"{Project(w)}/users/{World.UserId(Actor.Viewer)}", _projectManagers,
            _ => new { roleName = "Member" })
        {
            HasProject = true
        },
        new("RemoveProjectUserV1", HttpMethod.Delete, w => $"{Project(w)}/users/{World.UserId(Actor.Viewer)}", _projectManagers)
        {
            HasProject = true
        },
        new("JoinAllAccessProjectV1", HttpMethod.Post, w => $"{Project(w)}/join", [Actor.Colleague], _ => new { })
        {
            HasProject = true,

            // Existing members have nothing to join.
            Overrides = _projectMembers.ToDictionary(a => a, _ => HttpStatusCode.Conflict)
        },
        new("GetProjectActivitiesV1", HttpMethod.Get, w => $"/projectmanagement/projects/{w.ProjectId}/activities", _projectMembers)
        {
            HasProject = true
        },

        // Todos
        new("GetTodosByProjectV1", HttpMethod.Get, w => $"/todomanagement/projects/{w.ProjectId}/todos", _projectMembers)
        {
            HasProject = true
        },
        new("GetMyTodosV1", HttpMethod.Get, w => $"/todomanagement/workspaces/{w.WorkspaceId}/my-todos", _workspaceMembers)
        {
            HasWorkspace = true
        },
        new("CreateTodoV1", HttpMethod.Post, w => $"/todomanagement/projects/{w.ProjectId}/todos", _projectContributors,
            _ => new { text = "Boil water" })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("UpdateTodoV1", HttpMethod.Put, Todo, _projectContributors, _ => new { text = "Boil water" }) { HasTodo = true, RejectsArchived = true },
        new("ToggleTodoCompleteV1", HttpMethod.Post, w => $"{Todo(w)}/toggle-complete", _projectContributors) { HasTodo = true, RejectsArchived = true },
        new("DeleteTodoV1", HttpMethod.Delete, Todo, _projectContributors) { HasTodo = true, RejectsArchived = true },

        // Boards
        new("GetBoardV1", HttpMethod.Get, Board, _projectMembers) { HasProject = true },
        new("MoveTodoV1", HttpMethod.Post, w => $"{Todo(w)}/move", _projectContributors, w => new { columnId = w.OtherColumnId })
        {
            HasTodo = true,
            RejectsArchived = true
        },
        new("CreateBoardColumnV1", HttpMethod.Post, w => $"{Board(w)}/columns", _projectManagers, _ => new { name = "Review" })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("UpdateBoardColumnV1", HttpMethod.Put, Column, _projectManagers, _ => new { name = "Backlog", wipLimit = 5 })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("ReorderBoardColumnsV1", HttpMethod.Put, w => $"{Board(w)}/column-order", _projectManagers,
            w => new { columnIds = new[] { w.OtherColumnId, w.ColumnId, w.DoneColumnId } })
        {
            HasProject = true,
            RejectsArchived = true
        },
        new("DeleteBoardColumnV1", HttpMethod.Delete, w => $"{Column(w)}?targetColumnId={w.OtherColumnId}", _projectManagers)
        {
            HasProject = true,
            RejectsArchived = true
        },

        // Comments
        new("GetCommentsV1", HttpMethod.Get, w => $"{Todo(w)}/comments", _projectMembers) { HasTodo = true },
        new("CreateCommentV1", HttpMethod.Post, w => $"{Todo(w)}/comments", _projectContributors, _ => new { body = "Done" })
        {
            HasTodo = true,
            RejectsArchived = true
        },
        new("UpdateCommentV1", HttpMethod.Put, Comment, [Actor.Member], _ => new { body = "Changed" })
        {
            HasComment = true,
            RejectsArchived = true
        },
        new("DeleteCommentV1", HttpMethod.Delete, Comment, _projectContributors)
        {
            HasComment = true,
            RejectsArchived = true
        },

        // Notifications
        new("GetNotificationsV1", HttpMethod.Get, _ => "/notifications", _everyone),
        new("GetUnreadNotificationCountV1", HttpMethod.Get, _ => "/notifications/unread-count", _everyone),
        new("MarkNotificationReadV1", HttpMethod.Post, w => $"/notifications/{w.NotificationId}/read", [Actor.Owner])
        {
            // Notifications of others do not exist for the caller.
            Overrides = _everyone.Except([Actor.Owner]).ToDictionary(a => a, _ => HttpStatusCode.NotFound)
        },
        new("MarkAllNotificationsReadV1", HttpMethod.Post, _ => "/notifications/read-all", _everyone),
        new("GetNotificationPreferencesV1", HttpMethod.Get, _ => "/notifications/preferences", _everyone),
        new("UpdateNotificationPreferencesV1", HttpMethod.Put, _ => "/notifications/preferences", _everyone,
            _ => new { timeZoneId = "Europe/Berlin", disabledTypes = new[] { "TodoDueSoon" } })
    }.ToDictionary(c => c.Name);

    private static string Workspace(World.Ids w) => $"/projectmanagement/workspaces/{w.WorkspaceId}";

    private static string Project(World.Ids w) => $"{Workspace(w)}/projects/{w.ProjectId}";

    private static string Comment(World.Ids w) => $"/todomanagement/comments/{w.CommentId}";

    private static string Board(World.Ids w) => $"/todomanagement/projects/{w.ProjectId}/board";

    private static string Column(World.Ids w) => $"{Board(w)}/columns/{w.ColumnId}";

    private static string Todo(World.Ids w) => $"/todomanagement/todos/{w.TodoId}";
}

public sealed record EndpointCase(
    string Name,
    HttpMethod Method,
    Func<World.Ids, string> Path,
    Actor[] Allowed,
    Func<World.Ids, object>? Body = null)
{
    public bool HasWorkspace { get; init; }

    public bool HasProject { get; init; }

    public bool HasTodo { get; init; }

    public bool HasComment { get; init; }

    public bool RejectsArchived { get; init; }

    public Dictionary<Actor, HttpStatusCode> Overrides { get; init; } = [];

    public bool IsScoped => HasWorkspace || HasProject || HasTodo || HasComment;

    // Project routes that also carry a workspace id.
    public bool IsNestedInWorkspace => HasProject && Path(new World.Ids(default, default, default, default, default, default, default, default, default)).Contains("/workspaces/", StringComparison.Ordinal);

    public HttpStatusCode ExpectedFor(Actor actor)
    {
        if (actor == Actor.Anonymous)
        {
            return HttpStatusCode.Unauthorized;
        }

        return Overrides.TryGetValue(actor, out var status)
            ? status
            : Allowed.Contains(actor) ? HttpStatusCode.OK : IsHiddenFrom(actor) ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden;
    }

    private bool IsHiddenFrom(Actor actor) => IsScoped && actor is Actor.Outsider or Actor.Operator;
}
