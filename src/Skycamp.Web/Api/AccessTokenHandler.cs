using Skycamp.Web.Authentication;
using System.Net.Http.Headers;

namespace Skycamp.Web.Api;

public sealed class AccessTokenHandler(CurrentUserTokenAccessor accessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (await accessor.GetAccessTokenAsync(cancellationToken) is { } accessToken)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
