using Microsoft.AspNetCore.SignalR.Client;
using Skycamp.Web.Authentication;

namespace Skycamp.Web.Services;

public sealed class FeedConnectionFactory(IConfiguration configuration, CurrentUserTokenAccessor tokens, ILogger<FeedConnection> logger)
{
    public FeedConnection Create()
    {
        var retryPolicy = new FeedRetryPolicy();
        var baseUrl = configuration["services:apiservice:https:0"]
            ?? configuration["services:apiservice:http:0"]
            ?? throw new InvalidOperationException("The API service URL is missing from service discovery.");

        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(new Uri(baseUrl), "hubs/feed"), options => options.AccessTokenProvider = () => tokens.GetAccessTokenAsync(CancellationToken.None))
            .WithAutomaticReconnect(retryPolicy)
            .Build();

        return new FeedConnection(connection, retryPolicy, logger);
    }
}
