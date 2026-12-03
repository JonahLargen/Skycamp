using Microsoft.AspNetCore.WebUtilities;
using System.Globalization;

namespace Skycamp.Web.Api.Notifications;

public sealed class NotificationsApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    public Task<ApiResult<NotificationPage>> ListAsync(int limit, string? cursor = null, CancellationToken cancellationToken = default)
    {
        var url = QueryHelpers.AddQueryString("/notifications/v1", new Dictionary<string, string?>
        {
            ["limit"] = limit.ToString(CultureInfo.InvariantCulture),
            ["cursor"] = cursor
        });

        return GetAsync<NotificationPage>(url, cancellationToken);
    }

    public Task<ApiResult<UnreadCountResponse>> CountUnreadAsync(CancellationToken cancellationToken = default) =>
        GetAsync<UnreadCountResponse>("/notifications/unread-count/v1", cancellationToken);

    public Task<ApiResult> MarkReadAsync(Guid notificationId, CancellationToken cancellationToken = default) =>
        PostAsync($"/notifications/{notificationId}/read/v1", null, cancellationToken);

    public Task<ApiResult> MarkAllReadAsync(CancellationToken cancellationToken = default) =>
        PostAsync("/notifications/read-all/v1", null, cancellationToken);

    public Task<ApiResult<NotificationPreferences>> GetPreferencesAsync(CancellationToken cancellationToken = default) =>
        GetAsync<NotificationPreferences>("/notifications/preferences/v1", cancellationToken);

    public Task<ApiResult> UpdatePreferencesAsync(NotificationPreferencesRequest request, CancellationToken cancellationToken = default) =>
        PutAsync("/notifications/preferences/v1", request, cancellationToken);
}
