using Skycamp.Contracts.Events;
using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Skycamp.Contracts.Serialization;

public static class IntegrationEventSerializer
{
    private static readonly FrozenDictionary<string, JsonTypeInfo> _typesByName = new JsonTypeInfo[]
    {
        IntegrationEventJsonContext.Default.ProjectCreatedEventV1,
        IntegrationEventJsonContext.Default.TodoCreatedEventV1,
        IntegrationEventJsonContext.Default.TodoCompletedEventV1,
        IntegrationEventJsonContext.Default.TodoUncompletedEventV1,
        IntegrationEventJsonContext.Default.TodoTextEditedEventV1,
        IntegrationEventJsonContext.Default.TodoDueDateChangedEventV1,
        IntegrationEventJsonContext.Default.TodoMovedEventV1,
        IntegrationEventJsonContext.Default.TodoAssignedEventV1,
        IntegrationEventJsonContext.Default.ProjectArchivedEventV1,
        IntegrationEventJsonContext.Default.ProjectDeletedEventV1,
        IntegrationEventJsonContext.Default.ProjectRoleChangedEventV1,
        IntegrationEventJsonContext.Default.WorkspaceRoleChangedEventV1,
        IntegrationEventJsonContext.Default.CommentCreatedEventV1,
        IntegrationEventJsonContext.Default.CommentEditedEventV1,
        IntegrationEventJsonContext.Default.CommentDeletedEventV1,
        IntegrationEventJsonContext.Default.TodoDeletedEventV1
    }.ToFrozenDictionary(
        typeInfo => typeInfo.Type.GetCustomAttribute<EventTypeAttribute>()?.Name
            ?? throw new InvalidOperationException($"{typeInfo.Type.Name} has no {nameof(EventTypeAttribute)}."),
        StringComparer.Ordinal);

    private static readonly FrozenDictionary<Type, string> _namesByType =
        _typesByName.ToFrozenDictionary(entry => entry.Value.Type, entry => entry.Key);

    public static IReadOnlyCollection<string> TypeNames => _typesByName.Keys;

    public static string GetTypeName(Type eventType) => _namesByType.TryGetValue(eventType, out var name)
        ? name
        : throw new ArgumentException($"{eventType.Name} is not a registered integration event.", nameof(eventType));

    public static string Serialize(IIntegrationEvent integrationEvent)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        // Other kinds serialize with a local offset or with none, and consumers would read the wrong instant.
        if (integrationEvent.OccurredUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("OccurredUtc must have DateTimeKind.Utc.", nameof(integrationEvent));
        }

        return JsonSerializer.Serialize(integrationEvent, _typesByName[GetTypeName(integrationEvent.GetType())]);
    }

    public static bool IsKnownType(string typeName) => _typesByName.ContainsKey(typeName);

    // Throws JsonException when the payload does not match the contract for a known type.
    public static IIntegrationEvent Deserialize(string typeName, ReadOnlySpan<byte> payload)
    {
        if (!_typesByName.TryGetValue(typeName, out var typeInfo))
        {
            throw new ArgumentException($"'{typeName}' is not a registered integration event.", nameof(typeName));
        }

        var integrationEvent = JsonSerializer.Deserialize(payload, typeInfo) as IIntegrationEvent
            ?? throw new JsonException($"The payload of '{typeName}' is null.");

        if (integrationEvent.EventId == Guid.Empty || integrationEvent.OccurredUtc.Kind != DateTimeKind.Utc)
        {
            throw new JsonException($"The payload of '{typeName}' needs a non-empty eventId and a UTC occurredUtc.");
        }

        return integrationEvent;
    }
}
