using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Notifications;

namespace Skycamp.ApiService.Features.Notifications.GetNotificationPreferences;

public sealed record GetNotificationPreferencesQuery : IQuery<GetNotificationPreferencesResult>;

public sealed record GetNotificationPreferencesResult(string? TimeZoneId, IReadOnlyDictionary<NotificationType, bool> Types);

public sealed class GetNotificationPreferencesQueryHandler(ApplicationDbContext dbContext, ICurrentUser currentUser)
    : IQueryHandler<GetNotificationPreferencesQuery, GetNotificationPreferencesResult>
{
    public async Task<GetNotificationPreferencesResult> ExecuteAsync(GetNotificationPreferencesQuery query, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);

        var timeZoneId = await dbContext.Users.Where(u => u.Id == user.Id).Select(u => u.TimeZoneId).SingleAsync(ct);
        var stored = await dbContext.NotificationPreferences.Where(p => p.UserId == user.Id).ToDictionaryAsync(p => p.Type, p => p.IsEnabled, ct);

        return new GetNotificationPreferencesResult(
            timeZoneId,
            Enum.GetValues<NotificationType>().ToDictionary(t => t, t => stored.GetValueOrDefault(t, true)));
    }
}
