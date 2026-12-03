using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.Notifications.GetNotificationPreferences;

public sealed class GetNotificationPreferencesEndpoint
    : MessageEndpointWithoutRequest<GetNotificationPreferencesResponse, GetNotificationPreferencesQuery, GetNotificationPreferencesResult>
{
    public override void Configure()
    {
        Get("/notifications/preferences");
        Version(1);

        Description(b =>
        {
            b.WithName("GetNotificationPreferencesV1");
        });

        Summary(s =>
        {
            s.Summary = "Get notification preferences";
            s.Description = "Returns which types of notifications the caller receives and the time zone for reminders, which is UTC when empty.";
        });
    }

    public override GetNotificationPreferencesResponse MapFromResult(GetNotificationPreferencesResult e)
    {
        return new GetNotificationPreferencesResponse
        {
            TimeZoneId = e.TimeZoneId,
            Types = e.Types.Select(t => new GetNotificationPreferencesResponseType { Type = t.Key.ToString(), IsEnabled = t.Value }).ToList()
        };
    }

    public override GetNotificationPreferencesQuery MapToMessage()
    {
        return new GetNotificationPreferencesQuery();
    }
}

public sealed record GetNotificationPreferencesResponse
{
    public string? TimeZoneId { get; init; }
    public required List<GetNotificationPreferencesResponseType> Types { get; init; }
}

public sealed record GetNotificationPreferencesResponseType
{
    public required string Type { get; init; }
    public required bool IsEnabled { get; init; }
}
