using Skycamp.Web.Api.Activities;
using Skycamp.Web.Api.Boards;
using Skycamp.Web.Api.Comments;
using Skycamp.Web.Api.Notifications;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Api.Users;
using Skycamp.Web.Api.Workspaces;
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

        services.AddTransient(sp => new WorkspacesApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new WorkspaceMembersApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new ProjectsApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new ProjectMembersApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new TodosApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new CommentsApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new NotificationsApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new BoardsApiClient(CreateUserClient(sp)));
        services.AddTransient(sp => new ActivitiesApiClient(CreateUserClient(sp)));

        return services;
    }

    // IHttpClientFactory builds message handlers in a scope of its own and shares them between users, so a handler
    // added to its pipeline cannot see the circuit. The token handler is created in the scope of the component
    // and only the pooled handler below it comes from the factory.
    private static HttpClient CreateUserClient(IServiceProvider services)
    {
        var handler = new AccessTokenHandler(services.GetRequiredService<CurrentUserTokenAccessor>())
        {
            InnerHandler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ApiClientName)
        };

        return new HttpClient(handler, disposeHandler: false) { BaseAddress = _baseAddress };
    }
}
