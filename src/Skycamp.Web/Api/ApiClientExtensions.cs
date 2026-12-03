using Skycamp.Web.Authentication;

namespace Skycamp.Web.Api;

public static class ApiClientExtensions
{
    private const string ApiClientName = "apiservice";
    private static readonly Uri _baseAddress = new("https+http://apiservice");

    public static IServiceCollection AddApiClients(this IServiceCollection services)
    {
        services.AddHttpClient<UserDirectoryApiClient>(client => client.BaseAddress = _baseAddress);
        services.AddHttpClient(ApiClientName);

        // IHttpClientFactory builds message handlers in a scope of its own and shares them between users, so a handler
        // added to its pipeline cannot see the circuit. The token handler is created in the scope of the component
        // and only the pooled handler below it comes from the factory.
        services.AddTransient(sp =>
        {
            var handler = new AccessTokenHandler(sp.GetRequiredService<CurrentUserTokenAccessor>())
            {
                InnerHandler = sp.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ApiClientName)
            };

            return new ApplicationApiClient(new HttpClient(handler, disposeHandler: false) { BaseAddress = _baseAddress });
        });

        return services;
    }
}
