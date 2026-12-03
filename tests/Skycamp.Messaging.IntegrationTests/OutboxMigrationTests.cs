using Microsoft.EntityFrameworkCore;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using Skycamp.Messaging.IntegrationTests.Infrastructure;
using System.Text;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class OutboxMigrationTests(ContainersFixture containers) : DatabaseTest(containers)
{
    public override async ValueTask InitializeAsync()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync("AlignDeleteBehavior", Cancellation);
    }

    [Fact]
    public async Task Pending_rows_are_converted_to_the_versioned_contracts()
    {
        var userId = await AddLegacyUserAsync();
        var (workspaceId, projectId) = await AddLegacyProjectAsync(userId);
        var todoId = Guid.NewGuid();
        var deletedProjectId = Guid.NewGuid();
        var textEdited = await AddLegacyRowAsync(
            "TodoTextEditedEventV1",
            $$"""{"id":"{{todoId}}","projectId":"{{projectId}}","projectName":"Apollo","oldText":"a","newText":"b","updateUserId":"u","updateUserDisplayName":"Ada","updatedUtc":"2026-01-02T03:04:05Z"}""",
            second: 2);
        var projectCreated = await AddLegacyRowAsync(
            "ProjectCreatedEventV1",
            $$"""{"id":"{{projectId}}","workspaceId":"{{workspaceId}}","name":"Apollo","description":null,"createUserId":"u","createUserDisplayName":null,"isAllAccess":true}""",
            second: 1);
        var orphan = await AddLegacyRowAsync("TodoDeletedEventV1", $$"""{"id":"{{todoId}}","projectId":"{{deletedProjectId}}"}""", second: 3);

        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync(Cancellation);

        var rows = await dbContext.OutboxMessages.AsNoTracking().OrderBy(m => m.Sequence).ToListAsync(Cancellation);
        Assert.Equal([projectCreated, textEdited, orphan], rows.Select(r => r.Id));
        Assert.NotNull(rows[2].DeadLetteredOnUtc);

        var created = Assert.IsType<ProjectCreatedEventV1>(Deserialize(rows[0].Type, rows[0].Payload));
        Assert.Equal((projectCreated, projectId, workspaceId, "Apollo", true), (created.EventId, created.ProjectId, created.WorkspaceId, created.ProjectName, created.IsAllAccess));
        Assert.Equal(("u", null), (created.ActorUserId, created.ActorDisplayName));

        var edited = Assert.IsType<TodoTextEditedEventV1>(Deserialize(rows[1].Type, rows[1].Payload));
        Assert.Equal((todoId, "a", "b", "Ada"), (edited.TodoId, edited.OldText, edited.NewText, edited.ActorDisplayName));
        Assert.Equal(new DateTime(2026, 1, 2, 0, 0, 2, DateTimeKind.Utc), edited.OccurredUtc);
        Assert.Equal(edited.PartitionKey, rows[1].PartitionKey);
    }

    private static IIntegrationEvent Deserialize(string type, string payload)
    {
        return IntegrationEventSerializer.Deserialize(type, Encoding.UTF8.GetBytes(payload));
    }

    // The model is ahead of the schema at this point.
    private async Task<(Guid WorkspaceId, Guid ProjectId)> AddLegacyProjectAsync(string userId)
    {
        var workspaceId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO projectmgmt.Workspaces (Id, Name, CreateUserId, CreatedUtc, LastUpdatedUtc)
            VALUES ({workspaceId}, 'Workspace', {userId}, {now}, {now});
            INSERT INTO projectmgmt.Projects (Id, WorkspaceId, Name, IsAllAccess, CreateUserId, CreatedUtc, LastUpdatedUtc, Progress)
            VALUES ({projectId}, {workspaceId}, 'Apollo', 0, {userId}, {now}, {now}, 0);
            """,
            Cancellation);

        return (workspaceId, projectId);
    }

    private async Task<Guid> AddLegacyRowAsync(string typeName, string payload, int second)
    {
        var id = Guid.NewGuid();
        var type = $"Skycamp.Contracts.Events.{typeName}";
        var occurred = new DateTime(2026, 1, 2, 0, 0, second, DateTimeKind.Utc);

        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlAsync(
            $"INSERT INTO messaging.OutboxMessages (Id, Type, Payload, OccurredOnUtc) VALUES ({id}, {type}, {payload}, {occurred})",
            Cancellation);

        return id;
    }
}
