using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

// Two unrelated workspaces. Every actor except Anonymous and Stranger has a user, and Outsider owns the second workspace.
public sealed class World
{
    public const string TodoText = "Pitch the tents";
    public const string ProjectName = "Base camp";

    public static readonly DateOnly TodoDueDate = new(2030, 6, 1);

    public Guid WorkspaceId { get; private init; }
    public Guid ProjectId { get; private init; }
    public Guid ArchivedProjectId { get; private init; }
    public Guid ColumnId { get; private init; }
    public Guid OtherColumnId { get; private init; }
    public Guid DoneColumnId { get; private init; }
    public Guid TodoId { get; private init; }
    public Guid NotificationId { get; private init; }
    public Guid CommentId { get; private init; }
    public Guid ArchivedCommentId { get; private init; }
    public Guid ForeignCommentId { get; private init; }
    public Guid ArchivedTodoId { get; private init; }

    public Guid ForeignWorkspaceId { get; private init; }
    public Guid ForeignProjectId { get; private init; }
    public Guid ForeignTodoId { get; private init; }

    public Ids Own => new(WorkspaceId, ProjectId, ArchivedProjectId, TodoId, ColumnId, OtherColumnId, DoneColumnId, NotificationId, CommentId);

    public static string UserId(Actor actor) => $"user-{actor}";

    public static string Subject(Actor actor) => $"auth0|{actor}";

    public static async Task<World> SeedAsync(ApplicationDbContext db, CancellationToken ct)
    {
        Actor[] members = [Actor.Owner, Actor.Admin, Actor.Member, Actor.Viewer];

        foreach (var actor in Enum.GetValues<Actor>().Where(a => a is not (Actor.Anonymous or Actor.Stranger)))
        {
            db.Users.Add(NewUser(actor));
        }

        var workspace = new Workspace { Name = "Expedition", CreateUserId = UserId(Actor.Owner) };
        var foreignWorkspace = new Workspace { Name = "Rivals", CreateUserId = UserId(Actor.Outsider) };
        db.AddRange(workspace, foreignWorkspace);

        foreach (var actor in members)
        {
            AddToWorkspace(workspace, actor, Enum.Parse<Role>(actor.ToString()));
        }

        AddToWorkspace(workspace, Actor.Colleague, Role.Owner);
        AddToWorkspace(foreignWorkspace, Actor.Outsider, Role.Owner);

        var columns = new Dictionary<Project, IReadOnlyList<BoardColumn>>();
        var project = AddProject(workspace, ProjectName, members);
        var archived = AddProject(workspace, "Last season", members);
        archived.ArchivedUtc = DateTime.UtcNow;

        var foreignProject = AddProject(foreignWorkspace, "Rival camp", []);
        AddToProject(foreignProject, Actor.Outsider, Role.Owner);

        var todo = AddTodo(project, Actor.Owner);
        var foreignTodo = AddTodo(foreignProject, Actor.Outsider);
        var archivedTodo = AddTodo(archived, Actor.Owner);

        var comment = AddComment(todo, Actor.Member);
        var archivedComment = AddComment(archivedTodo, Actor.Member);
        var foreignComment = AddComment(foreignTodo, Actor.Outsider);

        var notification = new Notification
        {
            UserId = UserId(Actor.Owner),
            Type = NotificationType.TodoAssigned,
            Source = "seed",
            Subject = TodoText,
            CreatedUtc = DateTime.UtcNow
        };
        db.Add(notification);

        await db.SaveChangesAsync(ct);

        return new World
        {
            WorkspaceId = workspace.Id,
            ProjectId = project.Id,
            ColumnId = columns[project][0].Id,
            OtherColumnId = columns[project][1].Id,
            DoneColumnId = columns[project][2].Id,
            ArchivedProjectId = archived.Id,
            TodoId = todo.Id,
            ArchivedTodoId = archivedTodo.Id,
            CommentId = comment.Id,
            ArchivedCommentId = archivedComment.Id,
            ForeignCommentId = foreignComment.Id,
            NotificationId = notification.Id,
            ForeignWorkspaceId = foreignWorkspace.Id,
            ForeignProjectId = foreignProject.Id,
            ForeignTodoId = foreignTodo.Id
        };

        TodoComment AddComment(Todo target, Actor author)
        {
            var created = new TodoComment { Todo = target, AuthorId = UserId(author), Body = "Ready", CreatedUtc = DateTime.UtcNow };
            db.Add(created);

            return created;
        }

        void AddToWorkspace(Workspace target, Actor actor, Role role)
        {
            db.Add(new WorkspaceUser { Workspace = target, UserId = UserId(actor), RoleName = role });
        }

        void AddToProject(Project target, Actor actor, Role role)
        {
            db.Add(new ProjectUser { Project = target, UserId = UserId(actor), RoleName = role });
        }

        Project AddProject(Workspace target, string name, Actor[] actors)
        {
            var created = new Project
            {
                Workspace = target,
                Name = name,
                IsAllAccess = true,
                CreateUserId = UserId(target == workspace ? Actor.Owner : Actor.Outsider)
            };
            db.Add(created);
            columns[created] = BoardColumn.CreateDefaults(created);
            db.AddRange(columns[created]);

            foreach (var actor in actors)
            {
                AddToProject(created, actor, Enum.Parse<Role>(actor.ToString()));
            }

            return created;
        }

        Todo AddTodo(Project target, Actor creator)
        {
            var created = new Todo
            {
                Project = target,
                Column = columns[target][0],
                Rank = Rank.Between(null, null)!,
                Text = TodoText,
                DueDate = TodoDueDate,
                CreateUserId = UserId(creator),
                PrimaryAssigneeId = UserId(creator)
            };
            db.Add(created);

            db.Add(new ProjectActivity
            {
                Project = target,
                ActivityType = "TodoCreated",
                Message = "created a todo",
                UserId = UserId(creator)
            });

            return created;
        }
    }

    private static ApplicationUser NewUser(Actor actor)
    {
        var name = Subject(actor);

        return new ApplicationUser
        {
            Id = UserId(actor),
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = $"{actor}@example.test",
            DisplayName = $"The {actor}"
        };
    }

    public sealed record Ids(Guid WorkspaceId, Guid ProjectId, Guid ArchivedProjectId, Guid TodoId, Guid ColumnId, Guid OtherColumnId, Guid DoneColumnId, Guid NotificationId, Guid CommentId);
}
