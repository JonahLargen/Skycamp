using Microsoft.AspNetCore.SignalR.Client;

namespace Skycamp.Web.Services;

public sealed class FeedConnectionFactory(IConfiguration configuration, ICircuitTokenProvider tokenProvider)
{
    public HubConnection Create()
    {
        var baseUrl = configuration["services:apiservice:https:0"]
            ?? configuration["services:apiservice:http:0"]
            ?? throw new InvalidOperationException("The API service URL is missing from service discovery.");

        return new HubConnectionBuilder()
            .WithUrl(new Uri(new Uri(baseUrl), "hubs/feed"), options => options.AccessTokenProvider = tokenProvider.GetAccessTokenAsync)
            .WithAutomaticReconnect()
            .Build();
    }
}
