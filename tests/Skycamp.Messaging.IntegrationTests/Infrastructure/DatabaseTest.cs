using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.Messaging.IntegrationTests.Infrastructure;

// Every test gets a database, because a publisher claims whatever is pending.
public abstract class DatabaseTest(ContainersFixture containers) : IAsyncLifetime
{
    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected ContainersFixture Containers { get; } = containers;

    protected string ConnectionString { get; } = new SqlConnectionStringBuilder(containers.SqlConnectionString)
    {
        InitialCatalog = $"skycamp_{Guid.NewGuid():N}"
    }.ConnectionString;

    public virtual async ValueTask InitializeAsync()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(Cancellation);
    }

    public virtual async ValueTask DisposeAsync()
    {
        await using (var dbContext = CreateDbContext())
        {
            await dbContext.Database.EnsureDeletedAsync(CancellationToken.None);
        }

        GC.SuppressFinalize(this);
    }

    protected ApplicationDbContext CreateDbContext() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseSqlServer(ConnectionString)
        .Options);

    protected async Task<ApplicationUser> AddUserAsync(string name)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString("N"),
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            DisplayName = name,
            AvatarUrl = $"https://avatars.test/{name}"
        };

        await using var dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(Cancellation);

        return user;
    }

    // For tests that start from an older schema, which the model is ahead of.
    protected async Task<string> AddLegacyUserAsync()
    {
        var id = Guid.NewGuid().ToString("N");

        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO AspNetUsers (Id, UserName, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount, CreatedUtc)
            VALUES ({id}, {id}, 0, 0, 0, 0, 0, SYSUTCDATETIME())
            """,
            Cancellation);

        return id;
    }

    protected async Task<Workspace> AddWorkspaceAsync(params ApplicationUser[] members)
    {
        var workspace = new Workspace { Name = "Workspace", CreateUserId = members[0].Id };

        await using var dbContext = CreateDbContext();
        dbContext.Workspaces.Add(workspace);
        dbContext.WorkspaceUsers.AddRange(members.Select(m => new WorkspaceUser { WorkspaceId = workspace.Id, UserId = m.Id, RoleName = Role.Owner }));
        await dbContext.SaveChangesAsync(Cancellation);

        return workspace;
    }

    protected async Task<Project> AddProjectAsync(Workspace workspace, params ApplicationUser[] members)
    {
        var project = new Project { WorkspaceId = workspace.Id, Name = "Apollo", CreateUserId = members[0].Id };

        await using var dbContext = CreateDbContext();
        dbContext.Projects.Add(project);
        dbContext.ProjectUsers.AddRange(members.Select(m => new ProjectUser { ProjectId = project.Id, UserId = m.Id, RoleName = Role.Owner }));
        await dbContext.SaveChangesAsync(Cancellation);

        return project;
    }

    // Saved one by one so that the sequence follows the order of the arguments.
    protected async Task AddToOutboxAsync(params IEnumerable<IIntegrationEvent> events)
    {
        await using var dbContext = CreateDbContext();

        foreach (var integrationEvent in events)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(integrationEvent));
            await dbContext.SaveChangesAsync(Cancellation);
        }
    }

    protected async Task<OutboxMessage> GetRowAsync(Guid id)
    {
        await using var dbContext = CreateDbContext();

        return await dbContext.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id, Cancellation);
    }

    protected static async Task WaitUntilAsync(Func<Task<bool>> condition, string expectation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));

        while (!await condition())
        {
            try
            {
                await timer.WaitForNextTickAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!Cancellation.IsCancellationRequested)
            {
                Assert.Fail($"Timed out waiting until {expectation}.");
            }
        }
    }
}
