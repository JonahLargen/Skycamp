using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.MigrationService;

public sealed class DevelopmentData
{
    private readonly DateTime _now;
    private readonly ApplicationUser _alice;
    private readonly ApplicationUser _bob;
    private readonly ApplicationUser _carol;

    public DevelopmentData(IReadOnlyDictionary<DevelopmentUser, ApplicationUser> users, DateTime now)
    {
        _now = now;
        _alice = users[DevelopmentUsers.Alice];
        _bob = users[DevelopmentUsers.Bob];
        _carol = users[DevelopmentUsers.Carol];

        Workspaces = [ProductStudio(), Facilities()];
    }

    public IReadOnlyList<SeedWorkspace> Workspaces { get; }

    private SeedWorkspace ProductStudio()
    {
        var workspace = Workspace("7f0d1c00-0000-4000-8000-000000000001", "Product Studio", "Design and delivery of the customer products.", _alice, 60);

        return new SeedWorkspace(
            workspace,
            [Member(workspace, _alice, Role.Owner), Member(workspace, _bob, Role.Admin), Member(workspace, _carol, Role.Member)],
            [
                Project(
                    workspace, "Website Redesign", "Replace the marketing site before the autumn campaign.", _alice, 0.5m, (-30, 30), isAllAccess: false,
                    [(_alice, Role.Owner), (_bob, Role.Member), (_carol, Role.Viewer)],
                    [
                        new("Audit existing pages", _bob, CompletedDaysAgo: 18, DueInDays: -20, "List pages with no visits in the last quarter."),
                        new("Draft new navigation", _alice, CompletedDaysAgo: 9, DueInDays: -8),
                        new("Build landing page template", _bob, CompletedDaysAgo: null, DueInDays: 4),
                        new("Accessibility review", _carol, CompletedDaysAgo: null, DueInDays: 12, "Check contrast and keyboard order on every template.")
                    ]),
                Project(
                    workspace, "Mobile App Beta", "Invite-only beta for existing customers.", _bob, 0.25m, (-10, 60), isAllAccess: false,
                    [(_bob, Role.Owner), (_alice, Role.Admin)],
                    [
                        new("Set up crash reporting", _bob, CompletedDaysAgo: 3, DueInDays: -2),
                        new("Write beta invitation email", _alice, CompletedDaysAgo: null, DueInDays: 2),
                        new("Fix offline sync conflicts", _bob, CompletedDaysAgo: null, DueInDays: 9, "Edits made on two devices overwrite each other."),
                        new("Collect feedback questions", null, CompletedDaysAgo: null, DueInDays: null)
                    ]),
                Project(
                    workspace, "Design System", "Shared components for web and mobile.", _alice, 0.75m, (-45, 15), isAllAccess: true,
                    [(_alice, Role.Owner), (_carol, Role.Member)],
                    [
                        new("Document button states", _carol, CompletedDaysAgo: 14, DueInDays: -14),
                        new("Publish color tokens", _alice, CompletedDaysAgo: 6, DueInDays: -5),
                        new("Migrate form controls", _carol, CompletedDaysAgo: null, DueInDays: 7)
                    ])
            ]);
    }

    private SeedWorkspace Facilities()
    {
        var workspace = Workspace("7f0d1c00-0000-4000-8000-000000000002", "Facilities", "Office moves and building upkeep.", _carol, 40);

        return new SeedWorkspace(
            workspace,
            [Member(workspace, _carol, Role.Owner), Member(workspace, _alice, Role.Member)],
            [
                Project(
                    workspace, "Office Move", "Relocate the second floor.", _carol, 0.1m, (-5, 75), isAllAccess: false,
                    [(_carol, Role.Owner), (_alice, Role.Member)],
                    [
                        new("Compare moving quotes", _carol, CompletedDaysAgo: 1, DueInDays: 0),
                        new("Measure meeting rooms", _alice, CompletedDaysAgo: null, DueInDays: 6),
                        new("Book the freight elevator", _carol, CompletedDaysAgo: null, DueInDays: 20)
                    ])
            ]);
    }

    private Workspace Workspace(string id, string name, string description, ApplicationUser owner, int createdDaysAgo) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        Description = description,
        CreateUserId = owner.Id,
        CreatedUtc = _now.AddDays(-createdDaysAgo),
        LastUpdatedUtc = _now.AddDays(-createdDaysAgo)
    };

    private static WorkspaceUser Member(Workspace workspace, ApplicationUser user, Role role) => new()
    {
        WorkspaceId = workspace.Id,
        UserId = user.Id,
        RoleName = role,
        JoinedUtc = workspace.CreatedUtc
    };

    private SeedProject Project(
        Workspace workspace,
        string name,
        string description,
        ApplicationUser owner,
        decimal progress,
        (int Start, int End) daysFromNow,
        bool isAllAccess,
        (ApplicationUser User, Role Role)[] members,
        SeedTodo[] todos)
    {
        var createdUtc = _now.AddDays(daysFromNow.Start);
        var project = new Project
        {
            Id = Guid.CreateVersion7(createdUtc),
            WorkspaceId = workspace.Id,
            Name = name,
            Description = description,
            IsAllAccess = isAllAccess,
            CreateUserId = owner.Id,
            Progress = progress,
            StartDate = Day(daysFromNow.Start),
            EndDate = Day(daysFromNow.End),
            CreatedUtc = createdUtc,
            LastUpdatedUtc = _now.AddDays(-1)
        };

        foreach (var (user, role) in members)
        {
            project.Users.Add(new ProjectUser { UserId = user.Id, RoleName = role, JoinedUtc = createdUtc, IsFavorite = user == owner });
        }

        var columns = BoardColumn.CreateDefaults(project);
        var entities = new List<Todo>();
        string? rank = null;
        var activities = new List<ProjectActivity>();

        for (var i = 0; i < todos.Length; i++)
        {
            var todo = todos[i];
            var todoCreatedUtc = createdUtc.AddHours(i + 1);
            DateTime? completedUtc = todo.CompletedDaysAgo is { } daysAgo ? _now.AddDays(-daysAgo) : null;

            entities.Add(new Todo
            {
                ProjectId = project.Id,
                Column = columns.First(c => c.IsDone == completedUtc is not null),
                Rank = rank = Rank.Between(rank, after: null)!,
                Text = todo.Text,
                Notes = todo.Notes,
                DueDate = todo.DueInDays is { } dueInDays ? Day(dueInDays) : null,
                PrimaryAssigneeId = todo.Assignee?.Id,
                IsCompleted = completedUtc is not null,
                CompletedUtc = completedUtc,
                CreateUserId = owner.Id,
                CreatedUtc = todoCreatedUtc,
                LastUpdatedUtc = completedUtc ?? todoCreatedUtc
            });

            activities.Add(Activity(project, "TodoCreated", todo.Text, owner, todoCreatedUtc));

            if (completedUtc is { } occurredUtc)
            {
                activities.Add(Activity(project, "TodoCompleted", todo.Text, todo.Assignee ?? owner, occurredUtc));
            }
        }

        return new SeedProject(project, columns, entities, activities);
    }

    private static ProjectActivity Activity(Project project, string type, string message, ApplicationUser user, DateTime occurredUtc) => new()
    {
        ProjectId = project.Id,
        ActivityType = type,
        Message = message,
        UserId = user.Id,
        UserDisplayName = user.DisplayName,
        OccurredUtc = occurredUtc
    };

    private DateOnly Day(int daysFromNow) => DateOnly.FromDateTime(_now).AddDays(daysFromNow);

    private sealed record SeedTodo(string Text, ApplicationUser? Assignee, int? CompletedDaysAgo, int? DueInDays, string? Notes = null);
}
