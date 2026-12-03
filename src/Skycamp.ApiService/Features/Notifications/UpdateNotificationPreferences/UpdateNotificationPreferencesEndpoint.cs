using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Data.Notifications;

namespace Skycamp.ApiService.Features.Notifications.UpdateNotificationPreferences;

public sealed class UpdateNotificationPreferencesEndpoint
    : MessageEndpointWithoutResponse<UpdateNotificationPreferencesRequest, UpdateNotificationPreferencesCommand>
{
    public override void Configure()
    {
        Put("/notifications/preferences");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateNotificationPreferencesV1");
        });

        Summary(s =>
        {
            s.Summary = "Update notification preferences";
            s.Description = "Replaces the caller's preferences. Types that are not listed as disabled are enabled, and reminders follow UTC without a time zone.";
        });
    }

    public override UpdateNotificationPreferencesCommand MapToMessage(UpdateNotificationPreferencesRequest r)
    {
        return new UpdateNotificationPreferencesCommand
        {
            TimeZoneId = string.IsNullOrWhiteSpace(r.TimeZoneId) ? null : r.TimeZoneId.Trim(),
            DisabledTypes = r.DisabledTypes
        };
    }
}

public sealed record UpdateNotificationPreferencesRequest
{
    public string? TimeZoneId { get; init; }
    public List<NotificationType> DisabledTypes { get; init; } = [];
}
