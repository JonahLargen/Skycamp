using Microsoft.AspNetCore.WebUtilities;
using System.Globalization;

namespace Skycamp.Web.Api.Activities;

public sealed class ActivitiesApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    public Task<ApiResult<ActivityPage>> ListAsync(Guid projectId, int limit, string? cursor = null, CancellationToken cancellationToken = default)
    {
        var url = QueryHelpers.AddQueryString($"/projectmanagement/projects/{projectId}/activities/v1", new Dictionary<string, string?>
        {
            ["limit"] = limit.ToString(CultureInfo.InvariantCulture),
            ["cursor"] = cursor
        });

        return GetAsync<ActivityPage>(url, cancellationToken);
    }
}
