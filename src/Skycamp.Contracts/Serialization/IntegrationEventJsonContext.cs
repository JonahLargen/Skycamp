using Skycamp.Contracts.Events;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Skycamp.Contracts.Serialization;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectNullableAnnotations = true, NumberHandling = JsonNumberHandling.Strict)]
[JsonSerializable(typeof(ProjectCreatedEventV1))]
[JsonSerializable(typeof(TodoCreatedEventV1))]
[JsonSerializable(typeof(TodoCompletedEventV1))]
[JsonSerializable(typeof(TodoUncompletedEventV1))]
[JsonSerializable(typeof(TodoTextEditedEventV1))]
[JsonSerializable(typeof(TodoDueDateChangedEventV1))]
[JsonSerializable(typeof(TodoMovedEventV1))]
[JsonSerializable(typeof(TodoAssignedEventV1))]
[JsonSerializable(typeof(ProjectArchivedEventV1))]
[JsonSerializable(typeof(ProjectDeletedEventV1))]
[JsonSerializable(typeof(ProjectRoleChangedEventV1))]
[JsonSerializable(typeof(WorkspaceRoleChangedEventV1))]
[JsonSerializable(typeof(TodoDeletedEventV1))]
[JsonSerializable(typeof(CommentCreatedEventV1))]
[JsonSerializable(typeof(CommentEditedEventV1))]
[JsonSerializable(typeof(CommentDeletedEventV1))]
internal sealed partial class IntegrationEventJsonContext : JsonSerializerContext;
