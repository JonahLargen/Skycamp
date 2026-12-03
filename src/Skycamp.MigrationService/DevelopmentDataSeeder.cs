using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.MigrationService;

// Each workspace is keyed by a fixed id and added only while that id is missing, so a restart neither duplicates data
// nor reverts edits.
public sealed partial class DevelopmentDataSeeder(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<DevelopmentDataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var users = await EnsureUsersAsync(now, cancellationToken);
        var data = new DevelopmentData(users, now);

        foreach (var workspace in data.Workspaces)
        {
            if (await dbContext.Workspaces.AnyAsync(w => w.Id == workspace.Workspace.Id, cancellationToken))
            {
                continue;
            }

            dbContext.Add(workspace.Workspace);
            dbContext.AddRange(workspace.Members);

            foreach (var project in workspace.Projects)
            {
                dbContext.Add(project.Project);
                dbContext.AddRange(project.Columns);
                dbContext.AddRange(project.Todos);
                dbContext.AddRange(project.Activities);
            }

            LogSeedingWorkspace(workspace.Workspace.Name);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyDictionary<DevelopmentUser, ApplicationUser>> EnsureUsersAsync(DateTime now, CancellationToken cancellationToken)
    {
        var users = new Dictionary<DevelopmentUser, ApplicationUser>();

        foreach (var developmentUser in DevelopmentUsers.All)
        {
            // Someone who signed in before the seeder first ran already has a user with a generated id.
            var user = await dbContext.Users.SingleOrDefaultAsync(u => u.UserName == developmentUser.Subject, cancellationToken);

            if (user is null)
            {
                user = developmentUser.ToApplicationUser(now.AddDays(-90));

                dbContext.Add(user);
                dbContext.Add(new IdentityUserLogin<string>
                {
                    LoginProvider = DevelopmentUsers.LoginProvider,
                    ProviderKey = developmentUser.Subject,
                    ProviderDisplayName = DevelopmentUsers.LoginProvider,
                    UserId = user.Id
                });
            }

            users[developmentUser] = user;
        }

        return users;
    }

    [LoggerMessage(LogLevel.Information, "Seeding workspace {Workspace}")]
    private partial void LogSeedingWorkspace(string workspace);
}

public sealed record SeedWorkspace(Workspace Workspace, IReadOnlyList<WorkspaceUser> Members, IReadOnlyList<SeedProject> Projects);

public sealed record SeedProject(Project Project, IReadOnlyList<BoardColumn> Columns, IReadOnlyList<Todo> Todos, IReadOnlyList<ProjectActivity> Activities);
