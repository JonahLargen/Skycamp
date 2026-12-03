using StackExchange.Redis;

namespace Skycamp.ApiService.Configuration;

public static class FeedExtensions
{
    // One replica handles each event, while the connections of its recipients are spread over all of them.
    public static IServiceCollection AddFeedHub(this IServiceCollection services, string? redisConnectionString)
    {
        ArgumentException.ThrowIfNullOrEmpty(redisConnectionString);

        services.AddSignalR().AddStackExchangeRedis(options =>
        {
            options.Configuration = ConfigurationOptions.Parse(redisConnectionString);
            options.Configuration.AbortOnConnectFail = false;
            options.Configuration.ChannelPrefix = RedisChannel.Literal("skycamp-feed");
        });

        return services;
    }
}
