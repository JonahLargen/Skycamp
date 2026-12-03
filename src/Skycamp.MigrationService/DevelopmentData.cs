using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.MigrationService;

public sealed class DevelopmentData
{
    private const int UndatedProjectAge = 25;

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
                        new("Audit existing pages", _bob, CompletedDaysAgo: 18, DueInDays: -20, Notes: "List pages with no visits in the last quarter."),
                        new("Draft new navigation", _alice, CompletedDaysAgo: 9, DueInDays: -8),
                        new("Approve the new photography", _alice, DueInDays: -2, CreatedDaysAgo: 6),
                        new("Build landing page template", _bob, DueInDays: 4, CreatedDaysAgo: 4.2, IsInProgress: true),
                        new("Write the pricing page copy", _alice, DueInDays: 0, Notes: "Keep the three plans.", CreatedDaysAgo: 2.1, IsInProgress: true),
                        new("Accessibility review", _carol, DueInDays: 12, Notes: "Check contrast and keyboard order on every template.", CreatedDaysAgo: 1.4),
                        new("Plan the launch announcement", _alice, DueInDays: 18, CreatedDaysAgo: 0.9),
                        new("Collect quotes for the case studies", null, CreatedDaysAgo: 0.2)
                    ]),
                Project(
                    workspace, "Mobile App Beta", "Invite-only beta for existing customers.", _bob, 0.25m, (-10, 60), isAllAccess: false,
                    [(_bob, Role.Owner), (_alice, Role.Admin)],
                    [
                        new("Set up crash reporting", _bob, CompletedDaysAgo: 3, DueInDays: -2),
                        new("Write beta invitation email", _alice, DueInDays: 2),
                        new("Fix offline sync conflicts", _bob, DueInDays: 9, Notes: "Edits made on two devices overwrite each other.", CreatedDaysAgo: 1.1, IsInProgress: true),
                        new("Collect feedback questions", null, CreatedDaysAgo: 0.4)
                    ]),
                Project(
                    workspace, "Design System", "Shared components for web and mobile.", _alice, 0.75m, (-45, 15), isAllAccess: true,
                    [(_alice, Role.Owner), (_carol, Role.Member)],
                    [
                        new("Document button states", _carol, CompletedDaysAgo: 14, DueInDays: -14),
                        new("Publish color tokens", _alice, CompletedDaysAgo: 6, DueInDays: -5),
                        new("Migrate form controls", _carol, DueInDays: 7, IsInProgress: true),
                        new("Review icon set", _alice, CompletedDaysAgo: 0.12, DueInDays: 1, CreatedDaysAgo: 5)
                    ]),
                Project(
                    workspace, "Customer Portal", "Self-service for invoices and support requests.", _bob, 0.2m, (-40, 20), isAllAccess: false,
                    [(_bob, Role.Owner), (_alice, Role.Member), (_carol, Role.Member)],
                    [
                        new("Interview five customers", _carol, CompletedDaysAgo: 1.8, DueInDays: -3),
                        new("Choose an identity provider", _bob, DueInDays: -1, IsInProgress: true),
                        new("Map the support request flow", _alice, DueInDays: 5, CreatedDaysAgo: 3),
                        new("Estimate the invoice import", _bob, DueInDays: 10, CreatedDaysAgo: 0.6)
                    ]),
                Project(
                    workspace, "Billing Migration", "Move subscriptions to the new billing system.", _alice, 0.8m, (-55, -4), isAllAccess: false,
                    [(_alice, Role.Owner), (_bob, Role.Admin)],
                    [
                        new("Export active subscriptions", _bob, CompletedDaysAgo: 12, DueInDays: -12),
                        new("Compare invoices of both systems", _alice, DueInDays: -4, Notes: "The totals for March differ."),
                        new("Switch off the old system", _bob, DueInDays: 3, CreatedDaysAgo: 0.3)
                    ]),
                Project(
                    workspace, "Research Repository", "Findings from interviews and surveys.", _carol, 0.1m, dates: null, isAllAccess: true,
                    [(_carol, Role.Owner), (_alice, Role.Member)],
                    [
                        new("Agree on tags", _carol, CompletedDaysAgo: 2.6),
                        new("Upload the spring survey", _carol, CreatedDaysAgo: 0.75)
                    ]),
                Project(
                    workspace, "Spring Newsletter", "Monthly newsletter for customers.", _alice, 1m, (-58, -20), isAllAccess: false,
                    [(_alice, Role.Owner), (_carol, Role.Member)],
                    [
                        new("Send the last issue", _carol, CompletedDaysAgo: 21, DueInDays: -21)
                    ],
                    archivedDaysAgo: 19)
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
                        new("Measure meeting rooms", _alice, DueInDays: 6),
                        new("Book the freight elevator", _carol, DueInDays: 20)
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
        (int Start, int End)? dates,
        bool isAllAccess,
        (ApplicationUser User, Role Role)[] members,
        SeedTodo[] todos,
        int? archivedDaysAgo = null)
    {
        var createdUtc = _now.AddDays(dates?.Start ?? -UndatedProjectAge);
        var project = new Project
        {
            Id = Guid.CreateVersion7(createdUtc),
            WorkspaceId = workspace.Id,
            Name = name,
            Description = description,
            IsAllAccess = isAllAccess,
            CreateUserId = owner.Id,
            Progress = progress,
            StartDate = dates is { Start: var start } ? Day(start) : null,
            EndDate = dates is { End: var end } ? Day(end) : null,
            ArchivedUtc = archivedDaysAgo is { } archived ? _now.AddDays(-archived) : null,
            CreatedUtc = createdUtc,
            LastUpdatedUtc = createdUtc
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
            var todoCreatedUtc = todo.CreatedDaysAgo is { } createdDaysAgo ? _now.AddDays(-createdDaysAgo) : createdUtc.AddHours(i + 1);
            DateTime? completedUtc = todo.CompletedDaysAgo is { } daysAgo ? _now.AddDays(-daysAgo) : null;

            entities.Add(new Todo
            {
                ProjectId = project.Id,
                Column = completedUtc is not null ? columns.First(c => c.IsDone) : columns.Where(c => !c.IsDone).ElementAt(todo.IsInProgress ? 1 : 0),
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

        project.LastUpdatedUtc = activities.Max(a => a.OccurredUtc);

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

    private sealed record SeedTodo(
        string Text,
        ApplicationUser? Assignee,
        double? CompletedDaysAgo = null,
        int? DueInDays = null,
        string? Notes = null,
        double? CreatedDaysAgo = null,
        bool IsInProgress = false);
}
