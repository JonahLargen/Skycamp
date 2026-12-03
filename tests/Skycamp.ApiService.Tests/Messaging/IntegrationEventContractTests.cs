using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Skycamp.ApiService.Tests.Messaging;

// The fixtures are the wire format. Messages in this shape may be in flight or stored, so a change here needs a new
// version of the event.
public sealed class IntegrationEventContractTests
{
    private const string Envelope =
        """
        "eventId":"0193a1b2-0000-7000-8000-000000000001","occurredUtc":"2026-01-02T03:04:05.1234567Z","workspaceId":"aaaaaaaa-0000-0000-0000-000000000001","projectId":"bbbbbbbb-0000-0000-0000-000000000002","projectName":"Apollo","actorUserId":"user-1","actorDisplayName":"Ada"
        """;

    private static readonly Guid EventId = new("0193a1b2-0000-7000-8000-000000000001");
    private static readonly DateTime OccurredUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddTicks(1234567);
    private static readonly Guid WorkspaceId = new("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid ProjectId = new("bbbbbbbb-0000-0000-0000-000000000002");
    private static readonly Guid TodoId = new("cccccccc-0000-0000-0000-000000000003");

    private static readonly Dictionary<string, (IIntegrationEvent Event, string Json)> Fixtures = new()
    {
        ["project.created.v1"] = (
            new ProjectCreatedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                Description = "Moon",
                IsAllAccess = true
            },
            $$"""{{{Envelope}},"description":"Moon","isAllAccess":true}"""),
        ["todo.created.v1"] = (
            new TodoCreatedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch",
                Notes = "Soon",
                DueDate = new DateOnly(2026, 2, 3),
                PrimaryAssigneeId = "user-2",
                PrimaryAssigneeDisplayName = "Grace"
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch","notes":"Soon","dueDate":"2026-02-03","primaryAssigneeId":"user-2","primaryAssigneeDisplayName":"Grace"}"""),
        ["todo.completed.v1"] = (
            new TodoCompletedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch"
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch"}"""),
        ["todo.uncompleted.v1"] = (
            new TodoUncompletedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch"
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch"}"""),
        ["todo.text-edited.v1"] = (
            new TodoTextEditedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                OldText = "Launch",
                NewText = "Land"
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","oldText":"Launch","newText":"Land"}"""),
        ["todo.due-date-changed.v1"] = (
            new TodoDueDateChangedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch",
                OldDueDate = null,
                NewDueDate = new DateOnly(2026, 2, 3)
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch","oldDueDate":null,"newDueDate":"2026-02-03"}"""),
        ["todo.moved.v1"] = (
            new TodoMovedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch",
                FromColumnId = new Guid("dddddddd-0000-0000-0000-000000000004"),
                FromColumnName = "To do",
                ToColumnId = new Guid("eeeeeeee-0000-0000-0000-000000000005"),
                ToColumnName = "Done",
                ChangedCompletion = true
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch","fromColumnId":"dddddddd-0000-0000-0000-000000000004","fromColumnName":"To do","toColumnId":"eeeeeeee-0000-0000-0000-000000000005","toColumnName":"Done","changedCompletion":true}"""),
        ["todo.assigned.v1"] = (
            new TodoAssignedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch",
                OldAssigneeId = "user-1",
                AssigneeId = "user-2",
                AssigneeDisplayName = "Grace"
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch","oldAssigneeId":"user-1","assigneeId":"user-2","assigneeDisplayName":"Grace"}"""),
        ["project.archived.v1"] = (
            new ProjectArchivedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada"
            },
            $$"""{{{Envelope}}}"""),
        ["project.deleted.v1"] = (
            new ProjectDeletedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                IsAllAccess = true,
                MemberUserIds = ["user-1", "user-2"]
            },
            $$"""{{{Envelope}},"isAllAccess":true,"memberUserIds":["user-1","user-2"]}"""),
        ["project.role-changed.v1"] = (
            new ProjectRoleChangedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                UserId = "user-2",
                UserDisplayName = "Grace",
                OldRoleName = "Viewer",
                NewRoleName = "Admin"
            },
            $$"""{{{Envelope}},"userId":"user-2","userDisplayName":"Grace","oldRoleName":"Viewer","newRoleName":"Admin"}"""),
        ["workspace.role-changed.v1"] = (
            new WorkspaceRoleChangedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                WorkspaceName = "Space",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                UserId = "user-2",
                OldRoleName = "Viewer",
                NewRoleName = "Admin"
            },
            """{"eventId":"0193a1b2-0000-7000-8000-000000000001","occurredUtc":"2026-01-02T03:04:05.1234567Z","workspaceId":"aaaaaaaa-0000-0000-0000-000000000001","workspaceName":"Space","actorUserId":"user-1","actorDisplayName":"Ada","userId":"user-2","oldRoleName":"Viewer","newRoleName":"Admin"}"""),
        ["comment.created.v1"] = (
            new CommentCreatedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                CommentId = new Guid("dddddddd-0000-0000-0000-000000000004"),
                TodoId = TodoId,
                TodoText = "Launch"
            },
            $$"""{{{Envelope}},"commentId":"dddddddd-0000-0000-0000-000000000004","todoId":"cccccccc-0000-0000-0000-000000000003","todoText":"Launch"}"""),
        ["comment.edited.v1"] = (
            new CommentEditedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                CommentId = new Guid("dddddddd-0000-0000-0000-000000000004"),
                TodoId = TodoId,
                TodoText = "Launch"
            },
            $$"""{{{Envelope}},"commentId":"dddddddd-0000-0000-0000-000000000004","todoId":"cccccccc-0000-0000-0000-000000000003","todoText":"Launch"}"""),
        ["comment.deleted.v1"] = (
            new CommentDeletedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                CommentId = new Guid("dddddddd-0000-0000-0000-000000000004"),
                TodoId = TodoId,
                TodoText = "Launch"
            },
            $$"""{{{Envelope}},"commentId":"dddddddd-0000-0000-0000-000000000004","todoId":"cccccccc-0000-0000-0000-000000000003","todoText":"Launch"}"""),
        ["todo.deleted.v1"] = (
            new TodoDeletedEventV1
            {
                EventId = EventId,
                OccurredUtc = OccurredUtc,
                WorkspaceId = WorkspaceId,
                ProjectId = ProjectId,
                ProjectName = "Apollo",
                ActorUserId = "user-1",
                ActorDisplayName = "Ada",
                TodoId = TodoId,
                Text = "Launch"
            },
            $$"""{{{Envelope}},"todoId":"cccccccc-0000-0000-0000-000000000003","text":"Launch"}""")
    };

    public static TheoryData<string> TypeNames => [.. Fixtures.Keys];

    [Theory]
    [MemberData(nameof(TypeNames))]
    public void Event_serializes_to_the_published_format(string typeName)
    {
        var (integrationEvent, json) = Fixtures[typeName];

        Assert.Equal(typeName, IntegrationEventSerializer.GetTypeName(integrationEvent.GetType()));
        Assert.True(
            JsonElement.DeepEquals(JsonElement.Parse(json), JsonElement.Parse(IntegrationEventSerializer.Serialize(integrationEvent))),
            IntegrationEventSerializer.Serialize(integrationEvent));
    }

    [Theory]
    [MemberData(nameof(TypeNames))]
    public void Published_format_deserializes_to_the_event(string typeName)
    {
        var (expected, json) = Fixtures[typeName];

        var actual = IntegrationEventSerializer.Deserialize(typeName, Encoding.UTF8.GetBytes(json));

        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Equivalent(expected, actual, strict: true);
        Assert.Equal(DateTimeKind.Utc, actual.OccurredUtc.Kind);
    }

    [Fact]
    public void Every_event_is_registered_and_has_a_fixture()
    {
        var eventTypes = typeof(IIntegrationEvent).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false } && typeof(IIntegrationEvent).IsAssignableFrom(t))
            .ToList();

        Assert.Equal(
            eventTypes.Select(t => t.GetCustomAttribute<EventTypeAttribute>()?.Name).Order(),
            IntegrationEventSerializer.TypeNames.Order());
        Assert.Equal(IntegrationEventSerializer.TypeNames.Order(), Fixtures.Keys.Order());
        Assert.All(IntegrationEventSerializer.TypeNames, name => Assert.Matches(@"^[a-z-]+\.[a-z-]+\.v\d+$", name));
    }

    [Fact]
    public void Unknown_properties_are_ignored()
    {
        var json = Fixtures["todo.deleted.v1"].Json.Replace("\"text\"", "\"addedLater\":1,\"text\"", StringComparison.Ordinal);

        Assert.Equal(Fixtures["todo.deleted.v1"].Event, IntegrationEventSerializer.Deserialize("todo.deleted.v1", Encoding.UTF8.GetBytes(json)));
    }

    [Theory]
    [InlineData("\"text\":\"Launch\"", "\"text\":null")]
    [InlineData("\"text\":\"Launch\"", "\"other\":\"Launch\"")]
    [InlineData("0193a1b2-0000-7000-8000-000000000001", "00000000-0000-0000-0000-000000000000")]
    [InlineData("05.1234567Z", "05.1234567")]
    [InlineData("\"todoId\":\"cccccccc", "\"todoId\":\"nope")]
    public void Payload_that_breaks_the_contract_is_rejected(string original, string replacement)
    {
        var json = Fixtures["todo.deleted.v1"].Json;
        Assert.Contains(original, json);

        var payload = Encoding.UTF8.GetBytes(json.Replace(original, replacement, StringComparison.Ordinal));

        Assert.Throws<JsonException>(() => IntegrationEventSerializer.Deserialize("todo.deleted.v1", payload));
    }

    [Fact]
    public void Event_without_a_utc_timestamp_cannot_be_serialized()
    {
        var integrationEvent = (TodoDeletedEventV1)Fixtures["todo.deleted.v1"].Event with { OccurredUtc = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Unspecified) };

        Assert.Throws<ArgumentException>(() => IntegrationEventSerializer.Serialize(integrationEvent));
    }
}
